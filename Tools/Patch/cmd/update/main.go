// SimGT's offline installer. GUI mode asks for the existing app or executable.
// Command-line users can also supply a source path and an optional new path.
package main

import (
	"fmt"
	"os"
	"path/filepath"
	"runtime"
	"strings"

	"simgt/patch"
)

var payload []byte
var checksum string // SHA-256 of the embedded .sgp, set by the release script

func run(args []string) (string, error) {
	u, err := patch.Open(payload, checksum, runtime.GOOS)
	if err != nil {
		return "", err
	}
	var from, to string
	switch len(args) {
	case 0:
		from, err = choose()
		if err != nil || from == "" {
			return "", err
		}
	case 1, 2:
		from = args[0]
		if len(args) == 2 {
			to = args[1]
		}
	default:
		return "", fmt.Errorf("请指定 %s 的游戏路径，可另附新版输出路径", patch.Before)
	}
	from, err = filepath.Abs(from)
	if err != nil {
		return "", err
	}
	if runtime.GOOS == patch.Windows && strings.EqualFold(filepath.Base(from), "SimGT-Combined.exe") {
		from = filepath.Dir(from)
	}
	if to == "" {
		to, err = destination(from)
		if err != nil {
			return "", err
		}
	}
	to, err = filepath.Abs(to)
	if err != nil {
		return "", err
	}
	fmt.Printf("SimGT %s → %s\n%v\n", patch.Before, patch.After, from)
	percent := -1
	progress := func(done, total int) {
		current := 100 * done / total
		if current != percent {
			percent = current
			fmt.Printf("\r正在校验并生成新版本… %3d%%  ", current)
		}
	}
	err = u.Install(from, to, progress, verify)
	fmt.Println()
	if err != nil {
		return "", err
	}
	return to, nil
}

func main() {
	args := os.Args[1:]
	if len(args) == 1 && runtime.GOOS == patch.Mac && strings.HasPrefix(args[0], "-psn_") {
		args = nil
	}
	prepare()
	dest, err := run(args)
	if err == nil && dest == "" {
		return
	}
	var message string
	if err != nil {
		message = "更新未完成，原版已保留。\n\n" + err.Error()
		fmt.Fprintln(os.Stderr, message)
	} else {
		message = "SimGT " + patch.After + " 已生成，请从这里启动新版。\n\n" + dest + "\n\n原版和存档保持不变。联机前请所有车手升级。"
		fmt.Println(message)
	}
	if len(args) == 0 {
		dialog(message, err != nil)
	}
	if err != nil {
		os.Exit(1)
	}
}
