//go:build release

package main

import _ "embed"

//go:embed payload.bin
var shipped []byte

func init() { payload = shipped }
