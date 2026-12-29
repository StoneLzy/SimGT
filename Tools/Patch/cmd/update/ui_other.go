//go:build !windows && !darwin

package main

import "errors"

func prepare()                           {}
func choose() (string, error)            { return "", errors.New("unsupported platform") }
func destination(string) (string, error) { return choose() }
func verify(string) error                { return nil }
func dialog(string, bool)                {}
