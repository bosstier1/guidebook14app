#!/bin/sh
set -eu
gcc -std=c11 -Os -mabi=ms -mno-red-zone -fshort-wchar -fno-stack-protector -fno-asynchronous-unwind-tables -fno-ident -ffreestanding -fPIC -Wall -Wextra -c launcher.c -o launcher.o
ld -mi386pep --subsystem windows:6.0 --dynamicbase --nxcompat -e start --strip-all -o stub.exe launcher.o imports.def
