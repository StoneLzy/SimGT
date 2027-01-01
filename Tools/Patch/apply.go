package patch

import (
	"archive/zip"
	"bufio"
	"bytes"
	"crypto/sha256"
	"encoding/binary"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"io/fs"
	"os"
	"path/filepath"
	"sort"
	"strings"

	"simgt/patch/internal/reblock"
)

// The updater only accepts the archive embedded by its release build. Neither
// the patch nor the list of paths comes from the player's game directory.
type Update struct {
	manifest Manifest
	parts    map[string]*zip.File
}

func safeName(name string) bool {
	return name != "." && fs.ValidPath(name) && !strings.ContainsAny(name, "\\:\x00") && filepath.IsLocal(filepath.FromSlash(name))
}

func Open(data []byte, want, platform string) (*Update, error) {
	sum := sha256.Sum256(data)
	if hex.EncodeToString(sum[:]) != want {
		return nil, errors.New("补丁校验失败，请重新下载补丁")
	}
	zipReader, err := zip.NewReader(bytes.NewReader(data), int64(len(data)))
	if err != nil {
		return nil, err
	}
	u := &Update{parts: make(map[string]*zip.File)}
	for _, f := range zipReader.File {
		if !safeName(f.Name) || u.parts[f.Name] != nil || !f.Mode().IsRegular() {
			return nil, errors.New("补丁文件列表无效")
		}
		u.parts[f.Name] = f
	}
	meta, ok := u.parts["manifest.json"]
	if !ok || meta.UncompressedSize64 > 4<<20 {
		return nil, errors.New("补丁缺少版本信息")
	}
	r, err := meta.Open()
	if err != nil {
		return nil, err
	}
	defer r.Close()
	raw, err := io.ReadAll(r)
	if err != nil {
		return nil, err
	}
	m := &u.manifest
	if err = json.Unmarshal(raw, m); err != nil {
		return nil, err
	}
	if m.From != Before || m.To != After || m.Platform != platform || (platform != Windows && platform != Mac) || len(m.Files) == 0 {
		return nil, errors.New("补丁与平台或游戏版本不匹配")
	}
	seen := make(map[string]bool)
	expected := 1
	for _, e := range m.Files {
		key := strings.ToLower(e.Path)
		if !safeName(e.Path) || seen[key] || e.Mode > 0777 || e.Size < 0 || len(e.Old) != 64 || len(e.New) != 64 {
			return nil, fmt.Errorf("无效的文件记录 %q", e.Path)
		}
		seen[key] = true
		if e.Old != e.New {
			if u.parts["delta/"+e.Path] == nil {
				return nil, fmt.Errorf("缺少增量数据 %s", e.Path)
			}
			expected++
		}
	}
	if len(u.parts) != expected {
		return nil, errors.New("多余的补丁数据")
	}
	// Verify the version-specific managed DLL before copying large asset files.
	sort.SliceStable(m.Files, func(i, j int) bool {
		return filepath.Base(m.Files[i].Path) == "Assembly-CSharp.dll" && filepath.Base(m.Files[j].Path) != "Assembly-CSharp.dll"
	})
	return u, nil
}

// An unsigned varint gives (length << 1) | copy. Copy commands are followed
// by a 64-bit source offset. Literals are followed by exactly length bytes.
// Completing the final read also verifies the ZIP entry's CRC.
func rebuild(out io.Writer, src io.ReaderAt, size, limit int64, delta io.Reader, buf []byte) error {
	r := bufio.NewReader(delta)
	var decoder reblock.Decoder
	for limit > 0 {
		tag, err := binary.ReadUvarint(r)
		if err != nil {
			return err
		}
		// Zero was never a valid literal or copy length. On Mac it
		// denotes one repacked block followed by four bounded varints.
		if tag == 0 {
			data, err := decoder.Next(src, size, r)
			if err != nil {
				return err
			}
			if int64(len(data)) > limit {
				return errors.New("压缩资源超出目标文件范围")
			}
			n, err := out.Write(data)
			if err != nil {
				return err
			}
			if n != len(data) {
				return io.ErrShortWrite
			}
			limit -= int64(n)
			continue
		}
		n := int64(tag >> 1)
		if n == 0 || n > limit {
			return errors.New("无效的增量长度")
		}
		var part io.Reader = io.LimitReader(r, n)
		if tag&1 != 0 {
			offset, err := binary.ReadUvarint(r)
			if err != nil {
				return err
			}
			if n > size || offset > uint64(size-n) {
				return errors.New("增量超出原文件范围")
			}
			part = io.NewSectionReader(src, int64(offset), n)
		}
		written, err := io.CopyBuffer(out, part, buf)
		if err != nil {
			return err
		}
		if written != n {
			return io.ErrUnexpectedEOF
		}
		limit -= n
	}
	if _, err := r.ReadByte(); err != io.EOF {
		if err != nil {
			return err
		}
		return errors.New("增量数据长度不符")
	}
	return nil
}

func source(root *os.Root, name string) (*os.File, error) {
	// Reject links even to other files inside the same source installation.
	path := ""
	for _, s := range strings.Split(name, "/") {
		path = filepath.Join(path, s)
		info, err := root.Lstat(path)
		if err != nil {
			return nil, err
		}
		if info.Mode()&os.ModeSymlink != 0 {
			return nil, errors.New("原版文件不能是链接")
		}
	}
	f, err := root.Open(path)
	if err != nil {
		return nil, err
	}
	info, err := f.Stat()
	if err != nil || !info.Mode().IsRegular() {
		f.Close()
		if err != nil {
			return nil, err
		}
		return nil, errors.New("不是普通文件")
	}
	return f, nil
}

func (u *Update) write(base *os.Root, stage string, e Entry, buf []byte) error {
	src, err := source(base, e.Path)
	if err != nil {
		return fmt.Errorf("请确认 %s 原版已完整安装。%w", Before, err)
	}
	defer src.Close()
	changed := e.Old != e.New
	if changed {
		got, err := Digest(src)
		if err != nil {
			return err
		}
		if got != e.Old {
			return errors.New("与 " + Before + " 原版不符，请确认版本和文件完整性")
		}
	}
	path := filepath.Join(stage, filepath.FromSlash(e.Path))
	if err := os.MkdirAll(filepath.Dir(path), 0755); err != nil {
		return err
	}
	f, err := os.OpenFile(path, os.O_WRONLY|os.O_CREATE|os.O_EXCL, os.FileMode(e.Mode))
	if err != nil {
		return err
	}
	h := sha256.New()
	out := io.MultiWriter(f, h)
	if changed {
		err = u.applyDelta(src, e, out, buf)
	} else {
		var n int64
		n, err = io.CopyBuffer(out, src, buf)
		if err == nil && n != e.Size {
			err = errors.New(Before + " 原版文件大小不匹配")
		}
	}
	closeErr := f.Close()
	if err != nil {
		return err
	}
	if closeErr != nil {
		return closeErr
	}
	if hex.EncodeToString(h.Sum(nil)) != e.New {
		return errors.New("文件校验失败，请确认 " + Before + " 原版文件完整")
	}
	return nil
}

func (u *Update) applyDelta(src *os.File, e Entry, out io.Writer, buf []byte) error {
	info, err := src.Stat()
	if err != nil {
		return err
	}
	r, err := u.parts["delta/"+e.Path].Open()
	if err != nil {
		return err
	}
	defer r.Close()
	return rebuild(out, src, info.Size(), e.Size, r, buf)
}

func available(path string) error {
	if _, err := os.Lstat(path); err == nil {
		return fmt.Errorf("目标已存在，请先移走或改名再更新。%s", path)
	} else if !os.IsNotExist(err) {
		return err
	}
	return nil
}

// Build beside the target. The old installation and player profiles are
// never opened for writing. Publish the complete directory in one rename.
func (u *Update) Install(from, to string, progress func(int, int), verify func(string) error) error {
	root, err := os.OpenRoot(from)
	if err != nil {
		return err
	}
	defer root.Close()
	if err = available(to); err != nil {
		return err
	}
	stage, err := os.MkdirTemp(filepath.Dir(to), ".simgt-update-*")
	if err != nil {
		return fmt.Errorf("请在有写入权限的文件夹中安装。%w", err)
	}
	defer os.RemoveAll(stage)
	dest := "Combined"
	if u.manifest.Platform == Mac {
		dest = "SimGT.app"
	}
	dest = filepath.Join(stage, dest)
	buf := make([]byte, 256<<10)
	for i, e := range u.manifest.Files {
		if progress != nil {
			progress(i, len(u.manifest.Files))
		}
		if err = u.write(root, dest, e, buf); err != nil {
			return fmt.Errorf("%s\n%w", e.Path, err)
		}
	}
	if verify != nil {
		if err = verify(dest); err != nil {
			return err
		}
	}
	if err = available(to); err != nil {
		return err
	}
	if err = os.Rename(dest, to); err != nil {
		return err
	}
	if progress != nil {
		progress(len(u.manifest.Files), len(u.manifest.Files))
	}
	return nil
}
