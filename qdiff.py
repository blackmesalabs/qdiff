#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-or-later
"""QDiff: side-by-side text and binary file comparison.

Copyright (C) 2026 BlackMesaLabs
Code generated with assistance from OpenAI Codex (GPT-6).
This program is free software: you can redistribute it and/or modify it under
the terms of the GNU General Public License as published by the Free Software
Foundation, either version 3 of the License, or (at your option) any later
version. This program is distributed in the hope that it will be useful, but
WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or
FITNESS FOR A PARTICULAR PURPOSE. See <https://www.gnu.org/licenses/>.
"""

import argparse
import difflib
import tkinter as tk
import tkinter.font as tkfont
from pathlib import Path
from tkinter import filedialog, messagebox, ttk
from typing import List, Optional, Tuple


class QDiff:
    COLORS = {"replace": "#fff0bd", "delete": "#ffd9d9", "insert": "#d9f2d9"}

    def __init__(self, root: tk.Tk, left: Optional[str] = None, right: Optional[str] = None):
        self.root = root
        root.title("QDiff (C)2026 BlackMesaLabs")
        root.geometry("1200x760")
        self.paths: List[Optional[Path]] = [None, None]
        self.blocks: List[Tuple[int, int]] = []
        self.current = -1
        self.syncing = False
        self.binary = [False, False]
        self.font_size = 11
        fixed_family = tkfont.nametofont("TkFixedFont", root=root).cget("family")
        self.code_font = tkfont.Font(root=root, family=fixed_family, size=self.font_size)
        self._build()
        if left:
            self.load(0, Path(left))
        if right:
            self.load(1, Path(right))
        if left and right:
            self.compare()

    def _build(self) -> None:
        bar = ttk.Frame(self.root, padding=8)
        bar.pack(fill="x")
        self.path_labels: List[tk.StringVar] = []
        self.pane_titles: List[tk.StringVar] = []
        for side, name in enumerate(("Left", "Right")):
            label = tk.StringVar(value="Choose a file…")
            self.path_labels.append(label)
            ttk.Button(bar, text=f"{name} file…", command=lambda s=side: self.choose(s)).pack(side="left", padx=4)
            ttk.Label(bar, textvariable=label, width=28, anchor="w").pack(side="left", padx=4)
            self.pane_titles.append(tk.StringVar(value=name))
        ttk.Button(bar, text="Compare", command=self.compare).pack(side="left", padx=4)
        ttk.Button(bar, text="◀ Previous", command=self.previous).pack(side="left", padx=4)
        ttk.Button(bar, text="Next ▶", command=self.next).pack(side="left", padx=4)
        ttk.Button(bar, text="A−", width=3, command=lambda: self.change_font(-1)).pack(side="left", padx=(12, 2))
        self.font_label = tk.StringVar(value=str(self.font_size))
        ttk.Label(bar, textvariable=self.font_label, width=2, anchor="center").pack(side="left")
        ttk.Button(bar, text="A+", width=3, command=lambda: self.change_font(1)).pack(side="left", padx=2)
        self.status = tk.StringVar(value="Select two text files to compare")
        ttk.Label(bar, textvariable=self.status, anchor="e").pack(side="right", padx=8)

        split = ttk.Panedwindow(self.root, orient="horizontal")
        split.pack(fill="both", expand=True, padx=8, pady=8)
        self.views: List[tk.Text] = []
        self.gutters: List[tk.Text] = []
        self.bars: List[ttk.Scrollbar] = []
        for side, _name in enumerate(("Left", "Right")):
            pane = ttk.Frame(split)
            split.add(pane, weight=1)
            ttk.Label(pane, textvariable=self.pane_titles[side], anchor="w").pack(fill="x", padx=4)
            body = ttk.Frame(pane)
            body.pack(fill="both", expand=True)
            gutter = tk.Text(body, width=5, padx=5, takefocus=False, state="disabled",
                             background="#f1f1f1", foreground="#777", wrap="none",
                             font=self.code_font, borderwidth=0)
            gutter.pack(side="left", fill="y")
            view = tk.Text(body, wrap="none", font=self.code_font, padx=6, pady=4, borderwidth=0)
            view.pack(side="left", fill="both", expand=True)
            ybar = ttk.Scrollbar(body, orient="vertical", command=lambda *a, s=side: self.scroll(s, *a))
            ybar.pack(side="right", fill="y")
            xbar = ttk.Scrollbar(pane, orient="horizontal", command=view.xview)
            xbar.pack(fill="x")
            view.configure(yscrollcommand=lambda first, last, s=side: self.on_yview(s, first, last),
                           xscrollcommand=xbar.set)
            self.views.append(view)
            self.gutters.append(gutter)
            self.bars.append(ybar)
        for tag, color in self.COLORS.items():
            for view in self.views:
                view.tag_configure(tag, background=color)
        for side, view in enumerate(self.views):
            view.bind("<MouseWheel>", lambda event, s=side: self.wheel(s, event))
            view.bind("<Control-o>", lambda _event, s=side: self.choose(s))
            view.bind("<Control-Return>", lambda _event: self.compare())
        self.root.bind("<F7>", lambda _event: self.next())
        self.root.bind("<Shift-F7>", lambda _event: self.previous())

    def choose(self, side: int) -> None:
        filename = filedialog.askopenfilename(title="Choose text file")
        if filename:
            self.load(side, Path(filename))

    def load(self, side: int, path: Path) -> None:
        try:
            data = path.read_bytes()
        except OSError as exc:
            messagebox.showerror("Could not open file", f"{path}\n\n{exc}")
            return
        # NUL bytes and invalid UTF-8 are strong indicators of binary content.
        try:
            decoded = data.decode("utf-8")
            is_binary = b"\x00" in data
        except UnicodeDecodeError:
            decoded = ""
            is_binary = True
        if is_binary:
            contents = self.hex_dump(data)
        else:
            contents = decoded
        self.binary[side] = is_binary
        self.paths[side] = path
        self.path_labels[side].set(str(path))
        self.pane_titles[side].set(path.name + (" [HEX]" if is_binary else ""))
        self.views[side].delete("1.0", "end")
        self.views[side].insert("1.0", contents)
        self.update_gutter(side)
        if all(self.paths):
            self.compare()

    @staticmethod
    def hex_dump(data: bytes) -> str:
        """Format bytes as offset, hexadecimal columns, and printable ASCII."""
        rows = []
        for offset in range(0, len(data), 16):
            chunk = data[offset:offset + 16]
            hex_columns = " ".join(f"{byte:02x}" for byte in chunk)
            hex_columns = f"{hex_columns:<47}"
            ascii_column = "".join(chr(byte) if 32 <= byte < 127 else "." for byte in chunk)
            rows.append(f"{offset:08x}  {hex_columns}  |{ascii_column}|\n")
        return "".join(rows)

    def change_font(self, amount: int) -> None:
        self.font_size = max(6, min(32, self.font_size + amount))
        self.code_font.configure(size=self.font_size)
        self.font_label.set(str(self.font_size))

    def lines(self, side: int) -> List[str]:
        return self.views[side].get("1.0", "end-1c").splitlines()

    def compare(self) -> None:
        if not all(self.paths):
            self.status.set("Choose both files first")
            return
        left, right = self.lines(0), self.lines(1)
        for view in self.views:
            for tag in self.COLORS:
                view.tag_remove(tag, "1.0", "end")
        self.blocks = []
        matcher = difflib.SequenceMatcher(a=left, b=right, autojunk=False)
        for op, i1, i2, j1, j2 in matcher.get_opcodes():
            if op == "equal":
                continue
            if op == "replace":
                self.paint(0, i1, i2, "replace")
                self.paint(1, j1, j2, "replace")
            elif op == "delete":
                self.paint(0, i1, i2, "delete")
                self.paint(1, j1, j1 + i2 - i1, "insert")
            else:
                self.paint(0, i1, i1 + j2 - j1, "insert")
                self.paint(1, j1, j2, "insert")
            self.blocks.append((i1, j1))
        self.current = -1
        modes = "  ·  ".join(f"{side}: HEX" for side in ("Left", "Right")
                             if self.binary[("Left", "Right").index(side)])
        summary = "Files are identical" if not self.blocks else f"{len(self.blocks)} change block(s)"
        self.status.set(f"{summary}{'  ·  ' + modes if modes else ''}")

    def paint(self, side: int, start: int, end: int, tag: str) -> None:
        if end <= start:
            index = f"{max(1, start + 1)}.0"
            self.views[side].tag_add(tag, index, f"{index} lineend +1c")
        else:
            self.views[side].tag_add(tag, f"{start + 1}.0", f"{end + 1}.0")

    def next(self) -> None:
        if self.blocks:
            self.current = (self.current + 1) % len(self.blocks)
            self.goto_current()

    def previous(self) -> None:
        if self.blocks:
            self.current = (self.current - 1) % len(self.blocks)
            self.goto_current()

    def goto_current(self) -> None:
        for side, line in enumerate(self.blocks[self.current]):
            self.views[side].see(f"{max(1, line + 1)}.0")
        self.status.set(f"Change {self.current + 1} of {len(self.blocks)}")

    def update_gutter(self, side: int) -> None:
        gutter = self.gutters[side]
        gutter.configure(state="normal")
        gutter.delete("1.0", "end")
        gutter.insert("1.0", "\n".join(str(i) for i in range(1, max(1, len(self.lines(side))) + 1)))
        gutter.configure(state="disabled")

    def on_yview(self, side: int, first: str, last: str) -> None:
        self.bars[side].set(first, last)
        self.gutters[side].yview_moveto(first)
        if not self.syncing:
            self.syncing = True
            other = 1 - side
            self.views[other].yview_moveto(first)
            self.gutters[other].yview_moveto(first)
            self.syncing = False

    def scroll(self, side: int, *args: str) -> None:
        self.views[side].yview(*args)
        self.views[1 - side].yview(*args)
        for gutter in self.gutters:
            gutter.yview(*args)

    def wheel(self, side: int, event: tk.Event) -> str:
        self.scroll(side, "scroll", -1 if event.delta > 0 else 1, "units")
        return "break"


def main() -> None:
    parser = argparse.ArgumentParser(description="Compare two text files side by side.")
    parser.add_argument("left", nargs="?", help="left-hand file")
    parser.add_argument("right", nargs="?", help="right-hand file")
    args = parser.parse_args()
    root = tk.Tk()
    QDiff(root, args.left, args.right)
    root.mainloop()


if __name__ == "__main__":
    main()
