//go:build darwin || linux

package main

import (
	"bytes"
	"math/rand"
	"os"
	"path/filepath"
	"runtime"
	"simgt/patch"
	"testing"
)

func TestRoundTrip(t *testing.T) {
	root := t.TempDir()
	in, out, patched, delta := filepath.Join(root, "from"), filepath.Join(root, "to"), filepath.Join(root, "installed"), filepath.Join(root, "test.sgp")
	check(os.Mkdir(in, 0755))
	check(os.Mkdir(out, 0755))
	base := make([]byte, block*80+48)
	_, err := rand.New(rand.NewSource(7)).Read(base)
	check(err)
	shifted := append([]byte("shifted"), base[block*3+111:]...)
	shifted = append(shifted, base[:block*2]...)
	shifted[block*2+500] ^= 21
	for name, pair := range map[string][2][]byte{
		"unchanged": {base, base}, "shifted": {base, shifted}, "replaced": {base, []byte("new")},
		"empty": {base, nil}, "from-zero": {nil, base[:63]},
	} {
		check(os.WriteFile(filepath.Join(in, name), pair[0], 0644))
		check(os.WriteFile(filepath.Join(out, name), pair[1], 0644))
	}
	platform := patch.Windows
	if runtime.GOOS == patch.Mac {
		platform = patch.Mac
	}
	build(in, out, delta, platform)
	b, err := os.ReadFile(delta)
	check(err)
	sum, err := patch.Digest(bytes.NewReader(b))
	check(err)
	u, err := patch.Open(b, sum, platform)
	check(err)
	check(u.Install(in, patched, nil, nil))
	entries, err := os.ReadDir(out)
	check(err)
	for _, d := range entries {
		a, err := os.ReadFile(filepath.Join(out, d.Name()))
		check(err)
		b, err := os.ReadFile(filepath.Join(patched, d.Name()))
		check(err)
		if !bytes.Equal(a, b) {
			t.Fatal(d.Name())
		}
	}
}
