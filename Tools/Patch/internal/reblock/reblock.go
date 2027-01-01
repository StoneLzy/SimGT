// Package reblock reuses compressed UnityFS content across shifted block
// boundaries. Only the patch builder parses the UnityFS directory. The
// installer receives bounded byte ranges in the verified delta stream.
package reblock

import (
	"bytes"
	"encoding/binary"
	"errors"
	"io"
)

const unit = 128 << 10

type Match struct {
	Start, End                  int
	Offset, First, Second, Skip int
}

type block struct{ offset, size int }

func (b block) bytes(data []byte) []byte { return data[b.offset : b.offset+b.size] }

// Only the inline, padded v8 directory with uncompressed/LZ4 data
// blocks is eligible. Other layouts keep the ordinary byte delta.
func directory(data []byte) []block {
	const header = "UnityFS\x00\x00\x00\x00\x08"
	if !bytes.HasPrefix(data, []byte(header)) {
		return nil
	}
	i := len(header)
	for j := 0; j < 2; j++ {
		length := bytes.IndexByte(data[i:], 0)
		if length < 0 || length > 128 {
			return nil
		}
		i += length + 1
	}
	be := binary.BigEndian
	if i+20 > len(data) || be.Uint64(data[i:]) != uint64(len(data)) || be.Uint32(data[i+16:]) != 0x243 {
		return nil
	}
	pos := (i + 20 + 15) &^ 15
	n, m := int(be.Uint32(data[i+8:])), int(be.Uint32(data[i+12:]))
	if n < 1 || m < 20 || m > 16<<20 || n > 16<<20 || pos+n > len(data) {
		return nil
	}
	table := make([]byte, m)
	if !decompress(data[pos:pos+n], table) {
		return nil
	}
	pos = (pos + n + 15) &^ 15
	count := int(be.Uint32(table[16:]))
	if count < 2 || count > (len(table)-20)/10 {
		return nil
	}
	blocks := make([]block, 0, count)
	// The last, usually partial block stays with the generic matcher.
	for j := 0; j < count-1; j++ {
		p := table[20+j*10:]
		size, format := int(be.Uint32(p[4:])), be.Uint16(p[8:])
		if be.Uint32(p) != unit || size <= 0 || pos+size > len(data) ||
			!(format == 0 && size == unit || format == 2 && size < unit) {
			return nil
		}
		blocks = append(blocks, block{pos, size})
		pos += size
	}
	return blocks
}

func expand(src, dst []byte) bool {
	if len(src) == len(dst) {
		copy(dst, src)
		return true
	}
	return decompress(src, dst)
}

// A single inserted byte can shift every subsequent 128 KiB block.
// Emit a command only if rebuilding produces the exact shipped bytes,
// including Unity's choice to leave an incompressible block raw.
func Find(old, target []byte) []Match {
	if !Available {
		return nil
	}
	a, b := directory(old), directory(target)
	var matches []Match
	pair := make([]byte, unit*2)
	wanted, packed := make([]byte, unit), make([]byte, unit+unit/255+16)
	prev := -1
	for i := 1; i < min(len(a), len(b)); i++ {
		if bytes.Equal(a[i].bytes(old), b[i].bytes(target)) {
			continue
		}
		if prev == i-1 {
			copy(pair[:unit], pair[unit:])
		} else if !expand(a[i-1].bytes(old), pair[:unit]) {
			return nil
		}
		if !expand(a[i].bytes(old), pair[unit:]) || !expand(b[i].bytes(target), wanted) {
			return nil
		}
		prev = i
		start := bytes.Index(pair, wanted)
		if start <= 0 || start >= unit || !bytes.Equal(compress(pair[start:start+unit], packed), b[i].bytes(target)) {
			continue
		}
		matches = append(matches, Match{b[i].offset, b[i].offset + b[i].size, a[i-1].offset, a[i-1].size, a[i].size, start})
	}
	return matches
}

// A decoder uses a fixed amount of scratch space and writes directly
// into the installer's existing file hash and staging file.
type Decoder struct{ pair, encoded []byte }

var invalid = errors.New("无效的压缩资源增量")

func (d *Decoder) Next(src io.ReaderAt, size int64, r io.ByteReader) ([]byte, error) {
	if !Available {
		return nil, invalid
	}
	var fields [4]uint64
	for i := range fields {
		v, err := binary.ReadUvarint(r)
		if err != nil {
			return nil, err
		}
		fields[i] = v
	}
	off, n, m, skip := fields[0], fields[1], fields[2], fields[3]
	if n == 0 || n > unit || m == 0 || m > unit || skip == 0 || skip >= unit ||
		size < 0 || off > uint64(size) || n+m > uint64(size)-off {
		return nil, invalid
	}
	if d.pair == nil {
		d.pair = make([]byte, 2*unit)
		d.encoded = make([]byte, 2*unit)
	}
	in := d.encoded[:n+m]
	if _, err := src.ReadAt(in, int64(off)); err != nil {
		return nil, err
	}
	if !expand(in[:n], d.pair[:unit]) || !expand(in[n:], d.pair[unit:]) {
		return nil, invalid
	}
	return compress(d.pair[skip:skip+unit], d.encoded), nil
}
