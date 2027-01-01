//go:build darwin || linux

// Compare unpacked distributable trees (including any shipped documentation).
// All matching and memory mapping happens on the release machine.
package main

import (
	"archive/zip"
	"bufio"
	"bytes"
	"encoding/binary"
	"encoding/json"
	"fmt"
	"io"
	"io/fs"
	"os"
	"path/filepath"
	"syscall"

	"simgt/patch"
	"simgt/patch/internal/reblock"
)

func check(err error) {
	if err != nil {
		panic(err)
	}
}

func mapped(path string) []byte {
	f, err := os.Open(path)
	check(err)
	defer f.Close()
	info, err := f.Stat()
	check(err)
	if !info.Mode().IsRegular() {
		panic(path)
	}
	if info.Size() == 0 {
		return nil
	}
	b, err := syscall.Mmap(int(f.Fd()), 0, int(info.Size()), syscall.PROT_READ, syscall.MAP_PRIVATE)
	check(err)
	return b
}
func release(b []byte) {
	if b != nil {
		check(syscall.Munmap(b))
	}
}

// Index blocks of the original and scan the new data at byte granularity.
// Check full matches before emitting a run. Shifted Unity asset contents can
// then share the same copy command, even above the 4 GiB offset boundary.
const block = 2048

func signature(b []byte) uint64 {
	word := binary.LittleEndian.Uint64
	return word(b)*0x9e3779b1 ^ word(b[block/3:])*0x85ebca77 ^ word(b[block-8:])*0xc2b2ae3d
}
func delta(w io.Writer, base, dst []byte, frames []reblock.Match) int {
	out := bufio.NewWriterSize(w, 128<<10)
	var tmp [binary.MaxVarintLen64]byte
	number := func(v int) { n := binary.PutUvarint(tmp[:], uint64(v)); _, err := out.Write(tmp[:n]); check(err) }
	sent := 0
	literal := func(b []byte) {
		if len(b) == 0 {
			return
		}
		number(len(b) << 1)
		_, err := out.Write(b)
		check(err)
		sent += len(b)
	}
	index := make(map[uint64]int, len(base)/block)
	for i := 0; i+block <= len(base); i += block {
		index[signature(base[i:])] = i
	}
	at, last, shift := 0, 0, 0
	for at < len(dst) {
		stop := len(dst)
		if len(frames) > 0 {
			f := frames[0]
			stop = f.Start
			if at == stop {
				literal(dst[last:at])
				number(0)
				number(f.Offset)
				number(f.First)
				number(f.Second)
				number(f.Skip)
				last, at = f.End, f.End
				frames = frames[1:]
				continue
			}
		}
		if at+block > stop {
			at = stop
			continue
		}
		match := at + shift
		if match < 0 || match+block > len(base) || !bytes.Equal(base[match:match+block], dst[at:at+block]) {
			var ok bool
			match, ok = index[signature(dst[at:])]
			if !ok || !bytes.Equal(base[match:match+block], dst[at:at+block]) {
				at++
				continue
			}
		}
		shift = match - at
		start, end := at, at+block
		limit := min(stop, len(base)-shift)
		for start > last && start+shift > 0 && base[start+shift-1] == dst[start-1] {
			start--
		}
		for end+block <= limit && bytes.Equal(base[end+shift:end+shift+block], dst[end:end+block]) {
			end += block
		}
		for end < limit && base[end+shift] == dst[end] {
			end++
		}
		literal(dst[last:start])
		number((end-start)<<1 | 1)
		number(start + shift)
		at, last = end, end
	}
	literal(dst[last:])
	check(out.Flush())
	return sent
}

func build(base, updated, target, platform string) {
	if platform != patch.Windows && platform != patch.Mac {
		panic("platform must be windows or darwin")
	}
	f, err := os.OpenFile(target, os.O_CREATE|os.O_WRONLY|os.O_EXCL, 0644)
	check(err)
	defer f.Close()
	z := zip.NewWriter(f)
	m := patch.Manifest{From: patch.Before, To: patch.After, Platform: platform}
	count, total := 0, 0
	check(filepath.WalkDir(updated, func(path string, d fs.DirEntry, err error) error {
		if err != nil {
			return err
		}
		if d.IsDir() {
			return nil
		}
		if !d.Type().IsRegular() {
			return fmt.Errorf("non-regular file %s", path)
		}
		info, err := d.Info()
		if err != nil {
			return err
		}
		name, err := filepath.Rel(updated, path)
		if err != nil {
			return err
		}
		name = filepath.ToSlash(name)
		old := mapped(filepath.Join(base, name))
		defer release(old)
		current := mapped(path)
		defer release(current)
		e := patch.Entry{Path: name, Mode: uint32(info.Mode().Perm()), Size: int64(len(current))}
		e.Old, err = patch.Digest(bytes.NewReader(old))
		check(err)
		e.New = e.Old
		if !bytes.Equal(old, current) {
			e.New, err = patch.Digest(bytes.NewReader(current))
			check(err)
			body, err := z.Create("delta/" + name)
			check(err)
			var frames []reblock.Match
			if platform == patch.Mac && name == "Contents/Resources/Data/data.unity3d" {
				frames = reblock.Find(old, current)
				fmt.Printf("%d byte-matched UnityFS blocks\n", len(frames))
			}
			n := delta(body, old, current, frames)
			fmt.Printf("%12d literal / %12d bytes  %s\n", n, len(current), name)
			total += n
			count++
		}
		m.Files = append(m.Files, e)
		return nil
	}))
	if count == 0 {
		panic("no changes")
	}
	manifest, err := z.Create("manifest.json")
	check(err)
	check(json.NewEncoder(manifest).Encode(m))
	check(z.Close())
	check(f.Sync())
	size, err := f.Stat()
	check(err)
	fmt.Printf("%d changed / %d files, %d literal, %d compressed bytes\n", count, len(m.Files), total, size.Size())
}
func main() {
	if len(os.Args) != 5 {
		panic("pack BASE_DIR NEW_DIR OUTPUT.sgp windows|darwin")
	}
	build(os.Args[1], os.Args[2], os.Args[3], os.Args[4])
}
