package main

import (
	"fmt"
	"os"
	"os/exec"
	"path/filepath"
	"strings"

	"simgt/patch"
)

func prepare() {}
func choose() (string, error) {
	script := `try
    set game to choose file of type {"com.apple.application-bundle"} with prompt "选择已安装的 SimGT ` + patch.Before + ` 应用。更新需要约 5 GB 空间，请等待完成提示。"
    return POSIX path of game
on error number -128
    return ""
end try`
	b, err := exec.Command("/usr/bin/osascript", "-e", script).Output()
	if err != nil {
		return "", fmt.Errorf("无法打开文件选择器。请从终端传入 SimGT.app 的路径。%w", err)
	}
	return strings.TrimSuffix(string(b), "\n"), nil
}

func destination(from string) (string, error) {
	parent := filepath.Dir(from)
	// A read-only disk image or protected Applications folder is a valid
	// source. In that case, use the player's own Applications directory.
	probe, err := os.MkdirTemp(parent, ".simgt-test-*")
	if err == nil {
		os.Remove(probe)
	} else {
		home, err := os.UserHomeDir()
		if err != nil {
			return "", err
		}
		parent = filepath.Join(home, "Applications")
		if err = os.MkdirAll(parent, 0755); err != nil {
			return "", err
		}
	}
	return filepath.Join(parent, "SimGT "+patch.After+".app"), nil
}

func verify(app string) error {
	if b, err := exec.Command("/usr/bin/codesign", "--verify", "--deep", "--strict", app).CombinedOutput(); err != nil {
		return fmt.Errorf("游戏签名验证失败。%w\n%s", err, b)
	}
	return nil
}

func dialog(message string, failed bool) {
	script := `on run argv
    display dialog (item 1 of argv) with title "SimGT ` + patch.After + `" buttons {"好"} default button "好"
end run`
	_ = exec.Command("/usr/bin/osascript", "-e", script, "--", message).Run()
}
