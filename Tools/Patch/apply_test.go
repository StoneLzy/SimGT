package patch

import (
	"archive/zip"
	"bytes"
	"encoding/binary"
	"encoding/json"
	"io"
	"os"
	"path/filepath"
	"runtime"
	"testing"
)

func must(t *testing.T, err error) {
	t.Helper()
	if err != nil {
		t.Fatal(err)
	}
}
func hash(data []byte) string { v, _ := Digest(bytes.NewReader(data)); return v }

// Keep test data independent of release number lengths. Exercise the
// local platform on macOS, with the existing fixture for other hosts.
var testPlatform, otherPlatform = Windows, Mac

func init() {
	if runtime.GOOS == Mac {
		testPlatform, otherPlatform = Mac, Windows
	}
}

func fixture(t *testing.T, name string, delta []byte) ([]byte, string) {
	t.Helper()
	var buf bytes.Buffer
	z := zip.NewWriter(&buf)
	m, err := z.Create("manifest.json")
	must(t, err)
	f := Entry{Path: name, Old: hash([]byte("SimGT " + Before)), New: hash([]byte("SimGT " + After)), Mode: 0755, Size: int64(len("SimGT " + After))}
	g := Entry{Path: "Data/store", Old: hash([]byte("unchanged")), New: hash([]byte("unchanged")), Mode: 0644, Size: 9}
	must(t, json.NewEncoder(m).Encode(Manifest{From: Before, To: After, Platform: testPlatform, Files: []Entry{f, g}}))
	p, err := z.Create("delta/" + name)
	must(t, err)
	_, err = p.Write(delta)
	must(t, err)
	must(t, z.Close())
	return buf.Bytes(), hash(buf.Bytes())
}

func TestInstall(t *testing.T) {
	good := append([]byte{13, 0, byte(2 * len(After))}, After...)
	for _, test := range []string{"normal", "wrong-base", "truncated", "missing", "modified", "destination", "bad-output", "symlink", "verification"} {
		t.Run(test, func(t *testing.T) {
			base := t.TempDir()
			src, dst := filepath.Join(base, "原版 "+Before), filepath.Join(base, "新版 "+After)
			must(t, os.MkdirAll(filepath.Join(src, "Data"), 0755))
			game := filepath.Join(src, "SimGT")
			old := []byte("SimGT " + Before)
			if test == "wrong-base" {
				old = []byte("SimGT 2.2.0")
			}
			must(t, os.WriteFile(game, old, 0755))
			data := filepath.Join(src, "Data/store")
			must(t, os.WriteFile(data, []byte("unchanged"), 0644))
			commands := good
			switch test {
			case "destination":
				must(t, os.WriteFile(dst, []byte("keep"), 0600))
			case "missing":
				must(t, os.Remove(data))
			case "modified":
				must(t, os.WriteFile(data, []byte("modified!"), 0644))
			case "truncated":
				commands = good[:3]
			case "bad-output":
				commands = append([]byte(nil), good...)
				commands[len(commands)-1] ^= 1
			case "symlink":
				must(t, os.Rename(filepath.Join(src, "Data"), filepath.Join(src, "actual")))
				if err := os.Symlink("actual", filepath.Join(src, "Data")); err != nil {
					t.Skip(err)
				}
			}
			archive, sum := fixture(t, "SimGT", commands)
			u, err := Open(archive, sum, testPlatform)
			must(t, err)
			verify := func(path string) error {
				if test == "verification" {
					return io.ErrUnexpectedEOF
				}
				b, err := os.ReadFile(filepath.Join(path, "SimGT"))
				must(t, err)
				if string(b) != "SimGT "+After {
					t.Fatal(string(b))
				}
				return nil
			}
			err = u.Install(src, dst, nil, verify)
			if (err == nil) != (test == "normal") {
				t.Fatalf("unexpected install result %v", err)
			}
			files, err := os.ReadDir(base)
			must(t, err)
			want := 1
			if test == "normal" || test == "destination" {
				want = 2
			}
			if len(files) != want {
				t.Fatalf("partial output %v", files)
			}
			if test == "destination" {
				b, err := os.ReadFile(dst)
				must(t, err)
				if string(b) != "keep" {
					t.Fatal("overwritten destination")
				}
			}
			if test == "normal" {
				b, err := os.ReadFile(filepath.Join(dst, "Data/store"))
				must(t, err)
				if string(b) != "unchanged" {
					t.Fatal("copy")
				}
				if err := u.Install(src, dst, nil, nil); err == nil {
					t.Fatal("overwrote existing version")
				}
			}
			b, err := os.ReadFile(game)
			must(t, err)
			if !bytes.Equal(b, old) {
				t.Fatal("modified original")
			}
		})
	}
}
func TestRejectBadManifest(t *testing.T) {
	for _, name := range []string{"../outside", "/root", "a//b", "..\\outside", "C:/file", "Data/store", "."} {
		data, sum := fixture(t, name, nil)
		if _, err := Open(data, sum, testPlatform); err == nil {
			t.Fatal(name)
		}
	}
	data, sum := fixture(t, "file", nil)
	if _, err := Open(data, sum, otherPlatform); err == nil {
		t.Fatal("wrong platform")
	}
	data[11] ^= 1
	if _, err := Open(data, sum, testPlatform); err == nil {
		t.Fatal("corrupt payload")
	}
}
func TestDeltaBounds(t *testing.T) {
	for _, bad := range [][]byte{{0}, {1, 0}, {7, 0}, {5, 1}, {4, 'a'}, {5, 0, 0}, {5, 255, 255, 255, 255, 255, 255, 255, 255, 255, 1}} {
		if err := rebuild(io.Discard, bytes.NewReader([]byte("ab")), 2, 2, bytes.NewReader(bad), make([]byte, 4096)); err == nil {
			t.Fatal(bad)
		}
	}
}
func TestLargeOffset(t *testing.T) {
	f, err := os.CreateTemp(t.TempDir(), "large")
	must(t, err)
	defer f.Close()
	const offset = 1<<32 + 170
	_, err = f.WriteAt([]byte("abc"), offset)
	must(t, err)
	delta := binary.AppendUvarint([]byte{7}, offset)
	var out bytes.Buffer
	must(t, rebuild(&out, f, offset+3, 3, bytes.NewReader(delta), make([]byte, 4096)))
	if out.String() != "abc" {
		t.Fatal("large file offset")
	}
}
