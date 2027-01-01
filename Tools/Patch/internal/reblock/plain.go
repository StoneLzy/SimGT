//go:build !darwin || !cgo || !unitylz4

package reblock

const Available = false

func decompress([]byte, []byte) bool { return false }
func compress([]byte, []byte) []byte { return nil }
