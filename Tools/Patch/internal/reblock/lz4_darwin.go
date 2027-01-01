//go:build darwin && cgo && unitylz4

package reblock

// #include <lz4.h>
import "C"

import "unsafe"

const Available = true

func ptr(b []byte) *C.char { return (*C.char)(unsafe.Pointer(&b[0])) }
func decompress(b, out []byte) bool {
	return int(C.LZ4_decompress_safe(ptr(b), ptr(out), C.int(len(b)), C.int(len(out)))) == len(out)
}
func compress(b, out []byte) []byte {
	n := int(C.LZ4_compress_default(ptr(b), ptr(out), C.int(len(b)), C.int(len(out))))
	if n <= 0 || n >= len(b) {
		return b
	}
	return out[:n]
}
