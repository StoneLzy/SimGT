//go:build darwin && cgo && unitylz4

package reblock

import (
	"bytes"
	"encoding/binary"
	"math/rand"
	"testing"
)

// Synthesize a v8 inline directory with both stored and compressed data.
func bundle(t *testing.T, data []byte) []byte {
	t.Helper()
	be := binary.BigEndian
	table := be.AppendUint32(make([]byte, 16), uint32((len(data)+unit-1)/unit))
	var payload []byte
	scratch := make([]byte, 2*unit)
	for len(data) > 0 {
		n := min(unit, len(data))
		b := compress(data[:n], scratch)
		format := uint16(2)
		if len(b) == n {
			format = 0
		}
		table = be.AppendUint32(table, uint32(n))
		table = be.AppendUint32(table, uint32(len(b)))
		table = be.AppendUint16(table, format)
		payload = append(payload, b...)
		data = data[n:]
	}
	table = be.AppendUint32(table, 0)
	compressed := compress(table, scratch)
	if len(compressed) >= len(table) {
		t.Fatal("expected compressed test directory")
	}
	header := []byte("UnityFS\x00\x00\x00\x00\x085.x.x\x006000.6.0f1\x00")
	pos := len(header)
	header = be.AppendUint64(header, 0)
	header = be.AppendUint32(header, uint32(len(compressed)))
	header = be.AppendUint32(header, uint32(len(table)))
	header = be.AppendUint32(header, 0x243)
	pad := func(b []byte) []byte { return append(b, make([]byte, (-len(b))&15)...) }
	b := append(pad(append(pad(header), compressed...)), payload...)
	be.PutUint64(b[pos:], uint64(len(b)))
	return b
}

func command(v ...uint64) *bytes.Reader {
	var data []byte
	for _, n := range v {
		data = binary.AppendUvarint(data, n)
	}
	return bytes.NewReader(data)
}

func TestShift(t *testing.T) {
	rng := rand.New(rand.NewSource(42))
	raw := make([]byte, 4*unit+123)
	rng.Read(raw)
	for _, at := range []int{0, 2 * unit} {
		copy(raw[at:], bytes.Repeat(raw[at:at+1024], unit/1024))
	}
	old := bundle(t, raw)
	if len(Find(old, old)) != 0 {
		t.Fatal("unchanged input must not trigger recompression")
	}
	for _, shift := range []int{1, 656, 2240} {
		target := bundle(t, append(make([]byte, shift), raw...))
		matches := Find(old, target)
		if len(matches) != 3 {
			t.Fatalf("shift %d, expected three regenerated blocks, got %d", shift, len(matches))
		}
		var dec Decoder
		for _, m := range matches {
			fields := command(uint64(m.Offset), uint64(m.First), uint64(m.Second), uint64(m.Skip))
			got, err := dec.Next(bytes.NewReader(old), int64(len(old)), fields)
			if err != nil || !bytes.Equal(got, target[m.Start:m.End]) || fields.Len() != 0 {
				t.Fatalf("shift %d, block %+v differs, err %v", shift, m, err)
			}
		}
	}
	// A change inside one block disqualifies only that block.
	changed := append(make([]byte, 656), raw...)
	changed[unit+8192] ^= 0xff
	if got := Find(old, bundle(t, changed)); len(got) != 2 {
		t.Fatalf("expected two exact matches after an edit, got %d", len(got))
	}
	for _, length := range []int{0, 11, 12, 22, 46, len(old) - 1} {
		if directory(old[:length]) != nil {
			t.Fatalf("accepted truncated header or file at %d", length)
		}
	}
}

func TestDecoderRejectsInvalidRanges(t *testing.T) {
	data := make([]byte, 2*unit)
	var d Decoder
	for _, fields := range [][]uint64{
		nil, {0, unit, unit}, {0, unit, unit, 0}, {0, unit, unit, unit},
		{0, 0, unit, 1}, {0, unit, 0, 1}, {0, unit + 1, unit - 1, 1},
		{0, unit - 1, unit + 1, 1}, {1, unit, unit, 1}, {^uint64(0), 1, 1, 1},
		{0, 1, unit, 1}, {0, unit, 1, 1},
	} {
		if _, err := d.Next(bytes.NewReader(data), int64(len(data)), command(fields...)); err == nil {
			t.Fatalf("accepted invalid command %v", fields)
		}
	}
}
