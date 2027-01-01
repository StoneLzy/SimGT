package main

import (
	"fmt"
	"path/filepath"
	"runtime"
	"syscall"
	"unsafe"

	"simgt/patch"
)

// OPENFILENAMEW follows the Windows x64 ABI. No PowerShell, network
// connection or separately installed runtime is required.
type openFileName struct {
	size                 uint32
	owner, instance      uintptr
	filter, custom       *uint16
	maxCustom, index     uint32
	file                 *uint16
	maxFile              uint32
	fileTitle            *uint16
	maxTitle             uint32
	directory, title     *uint16
	flags                uint32
	offset, extension    uint16
	defExt               *uint16
	data, hook           uintptr
	template             *uint16
	reserved             uintptr
	reservedFlags, extra uint32
}

func wide(s string) *uint16 {
	p, err := syscall.UTF16PtrFromString(s)
	if err != nil {
		panic(err)
	}
	return p
}
func prepare() {
	syscall.NewLazyDLL("kernel32.dll").NewProc("SetConsoleOutputCP").Call(65001)
}
func choose() (string, error) {
	dll := syscall.NewLazyDLL("comdlg32.dll")
	proc := dll.NewProc("GetOpenFileNameW")
	if err := proc.Find(); err != nil {
		return "", err
	}
	// CommDlgExtendedError is thread-local.
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()
	buffer := make([]uint16, 32768)
	filter := append(syscall.StringToUTF16("SimGT "+patch.Before+" (SimGT-Combined.exe)"), syscall.StringToUTF16("SimGT-Combined.exe")...)
	filter = append(filter, 0)
	var ofn openFileName
	ofn.size = uint32(unsafe.Sizeof(ofn))
	ofn.title = wide("选择 " + patch.Before + " 游戏文件夹内的 SimGT-Combined.exe")
	ofn.file = &buffer[0]
	ofn.maxFile = uint32(len(buffer))
	ofn.filter = &filter[0]
	ofn.index = 1
	// File and path must exist. Don't change the process working directory.
	ofn.flags = 0x1000 | 0x800 | 0x8 | 0x4 | 0x80000 | 0x02000000
	result, _, _ := proc.Call(uintptr(unsafe.Pointer(&ofn)))
	runtime.KeepAlive(&ofn)
	if result == 0 {
		code, _, _ := dll.NewProc("CommDlgExtendedError").Call()
		if code == 0 {
			return "", nil
		}
		return "", fmt.Errorf("无法打开游戏文件。请把 SimGT-Combined.exe 拖到补丁程序上。0x%x", code)
	}
	return syscall.UTF16ToString(buffer), nil
}
func destination(from string) (string, error) {
	return filepath.Join(filepath.Dir(from), "Combined-"+patch.After), nil
}
func verify(string) error { return nil }
func dialog(message string, failed bool) {
	icon := uintptr(0x40)
	if failed {
		icon = 0x10
	}
	syscall.NewLazyDLL("user32.dll").NewProc("MessageBoxW").Call(0, uintptr(unsafe.Pointer(wide(message))), uintptr(unsafe.Pointer(wide("SimGT "+patch.After))), icon)
}
