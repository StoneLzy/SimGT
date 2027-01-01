// Package patch rebuilds a specific release from verified local game files.
// It never executes files from the source installation or downloaded data.
package patch

import (
	"crypto/sha256"
	"encoding/hex"
	"io"
)

const (
	Before  = "3.0.1"
	After   = "3.0.2"
	Windows = "windows"
	Mac     = "darwin"
)

type Manifest struct {
	From, To, Platform string
	Files              []Entry
}

type Entry struct {
	Path     string
	Mode     uint32
	Size     int64
	Old, New string
}

func Digest(src io.Reader) (string, error) {
	h := sha256.New()
	if _, err := io.Copy(h, src); err != nil {
		return "", err
	}
	return hex.EncodeToString(h.Sum(nil)), nil
}
