"""将电视剧截图批量转换为卡图，可预览并选择 PSD 模板角标。"""
from pathlib import Path
import argparse
import json
import sys
from PIL import Image, ImageOps

HERE = Path(__file__).resolve().parent
ASSETS = HERE / 'assets'
with (ASSETS / 'badges.json').open(encoding='utf-8') as stream:
    BADGES = json.load(stream)['badges']
BADGE_BY_ID = {item['id']: item for item in BADGES}


def compose(source, badge=None, layout='height'):
    with Image.open(source) as original:
        image = ImageOps.exif_transpose(original).convert('RGBA')
        if layout == 'resize':
            # 保持比例铺满卡图画布，居中裁剪，不复制、不偏移。
            canvas = ImageOps.fit(image, (1250, 950), method=Image.Resampling.LANCZOS, centering=(0.5, 0.5))
        elif layout == 'height':
            factor = 950 / image.height
            image = image.resize((max(1, round(image.width * factor)), 950), Image.Resampling.LANCZOS)
            canvas = Image.new('RGBA', (1250, 950), (0, 0, 0, 0))
            x = round((1250 - image.width) / 2)
            canvas.alpha_composite(image, (x, 0))
            canvas.alpha_composite(image, (x, -50))
        else:
            raise ValueError('未知卡图处理方式')
    if badge:
        item = BADGE_BY_ID[badge]
        with Image.open(ASSETS / item['file']) as overlay:
            canvas.alpha_composite(overlay.convert('RGBA'))
    return canvas.resize((1000, 760), Image.Resampling.LANCZOS)


def convert(source, destination, badge=None, layout='height'):
    compose(source, badge, layout).save(destination, 'PNG')


def unused_path(folder, stem):
    candidate = folder / (stem + '.png')
    number = 2
    while candidate.exists():
        candidate = folder / f'{stem}_{number}.png'
        number += 1
    return candidate


def batch(sources, folder, badge=None, layout='height', selections=None):
    folder.mkdir(parents=True, exist_ok=True)
    errors = []
    count = 0
    for source in sources:
        try:
            destination = unused_path(folder, Path(source).stem)
            chosen = selections.get(str(source), badge) if selections is not None else badge
            convert(source, destination, chosen, layout)
            count += 1
        except Exception as exc:
            errors.append(f'{Path(source).name}：{exc}')
    return count, errors


class CardArtApp:
    def __init__(self, root, embedded=False):
        import tkinter as tk
        from tkinter import ttk
        from PIL import ImageTk
        self.root = root
        self.sources = []
        self.selections = {}
        self.photos = []
        self.preview_photo = None
        self.badge = tk.StringVar(value='')
        self.layout = tk.StringVar(value='height')
        self.output = tk.StringVar()
        self.status = tk.StringVar(value='添加截图后，选择角标即可预览。')
        if not embedded:
            root.title('新三国 · 批量卡图制作')
            root.geometry('1120x790')
            root.minsize(1100, 720)
        style = ttk.Style(root)
        if not embedded:
            style.configure('.', font=('Microsoft YaHei UI', 10))
        style.configure('Heading.TLabel', font=('Microsoft YaHei UI', 12, 'bold'))
        root.columnconfigure(1, weight=1)
        root.rowconfigure(0, weight=1)

        left = ttk.Frame(root, padding=14)
        left.grid(row=0, column=0, sticky='nsew')
        left.rowconfigure(2, weight=1)
        ttk.Label(left, text='1  添加截图', style='Heading.TLabel').grid(row=0, column=0, sticky='w')
        buttons = ttk.Frame(left)
        buttons.grid(row=1, column=0, pady=10, sticky='ew')
        ttk.Button(buttons, text='添加截图…', command=self.add_files).pack(side='left')
        ttk.Button(buttons, text='移除', command=self.remove_file).pack(side='left', padx=6)
        list_frame = ttk.Frame(left)
        list_frame.grid(row=2, column=0, sticky='nsew')
        list_frame.rowconfigure(0, weight=1)
        list_frame.columnconfigure(0, weight=1)
        self.file_list = tk.Listbox(list_frame, width=28, exportselection=False,
                                   font=('Microsoft YaHei UI', 10), selectmode='browse')
        self.file_list.grid(row=0, column=0, sticky='nsew')
        scrollbar = ttk.Scrollbar(list_frame, orient='vertical', command=self.file_list.yview)
        scrollbar.grid(row=0, column=1, sticky='ns')
        self.file_list.configure(yscrollcommand=scrollbar.set)
        self.file_list.bind('<<ListboxSelect>>', self.select_file)
        ttk.Label(left, text='每张截图可选择不同角标。\n同名输出自动编号，不覆盖原图。',
                  foreground='#555555').grid(row=3, column=0, sticky='w', pady=(12, 0))

        right = ttk.Frame(root, padding=(0, 14, 14, 8))
        right.grid(row=0, column=1, sticky='nsew')
        right.columnconfigure(0, weight=1)
        right.rowconfigure(3, weight=1)
        ttk.Label(right, text='2  选择角标', style='Heading.TLabel').grid(row=0, column=0, sticky='w')
        choices = ttk.Frame(right)
        choices.grid(row=1, column=0, sticky='ew', pady=(8, 4))
        all_choices = [{'id': '', 'label': '不添加'}] + BADGES
        for i, item in enumerate(all_choices):
            choices.columnconfigure(i, weight=1)
            frame = ttk.Frame(choices, padding=4)
            frame.grid(row=0, column=i, sticky='n')
            if item['id']:
                with Image.open(ASSETS / item['file']) as raw:
                    thumb = raw.convert('RGBA')
                    thumb = thumb.crop(thumb.getbbox())
                    thumb.thumbnail((130, 96), Image.Resampling.LANCZOS)
                tile = Image.new('RGBA', (134, 100), '#eeeeee')
                tile.alpha_composite(thumb, ((134-thumb.width)//2, (100-thumb.height)//2))
            else:
                tile = Image.new('RGBA', (134, 100), '#eeeeee')
            photo = ImageTk.PhotoImage(tile, master=root)
            self.photos.append(photo)
            label = ttk.Label(frame, image=photo)
            label.pack()
            label.bind('<Button-1>', lambda event, key=item['id']: self.choose_badge(key))
            ttk.Radiobutton(frame, text=item['label'], value=item['id'], variable=self.badge,
                            command=self.badge_changed).pack(pady=4)
        toolbar = ttk.Frame(right)
        toolbar.grid(row=2, column=0, sticky='ew', pady=6)
        ttk.Label(toolbar, text='截图布局：').pack(side='left')
        ttk.Radiobutton(toolbar, text='错位合成（默认）', variable=self.layout, value='height', command=self.refresh_preview).pack(side='left')
        ttk.Radiobutton(toolbar, text='仅缩放', variable=self.layout, value='resize', command=self.refresh_preview).pack(side='left')
        ttk.Button(toolbar, text='当前角标应用到全部', command=self.apply_all).pack(side='right')
        self.preview = tk.Canvas(right, background='#dedede', highlightthickness=0)
        self.preview.grid(row=3, column=0, sticky='nsew')
        self.preview.bind('<Configure>', lambda _: self.refresh_preview())
        ttk.Label(right, text='错位合成：复制层上移50像素；仅缩放：保持比例，居中裁剪，不偏移。输出1000×760 PNG',
                  foreground='#555555').grid(row=4, column=0, sticky='w', pady=(6, 0))

        bottom = ttk.Frame(root, padding=(14, 0, 14, 12))
        bottom.grid(row=1, column=0, columnspan=2, sticky='ew')
        bottom.columnconfigure(1, weight=1)
        ttk.Label(bottom, text='3  输出文件夹').grid(row=0, column=0, padx=(0, 10))
        ttk.Entry(bottom, textvariable=self.output).grid(row=0, column=1, sticky='ew')
        ttk.Button(bottom, text='浏览…', command=self.choose_output).grid(row=0, column=2, padx=8)
        self.export_button = ttk.Button(bottom, text='导出全部卡图', command=self.export)
        self.export_button.grid(row=0, column=3)
        ttk.Label(bottom, textvariable=self.status).grid(row=1, column=0, columnspan=4, sticky='w', pady=(8, 0))

    def current_source(self):
        selected = self.file_list.curselection()
        return self.sources[selected[0]] if selected else None

    def layout_key(self):
        return self.layout.get()

    def add_files(self):
        from tkinter import filedialog
        files = filedialog.askopenfilenames(parent=self.root, title='选择截图（可多选）',
            filetypes=[('截图', '*.png *.jpg *.jpeg *.webp *.bmp *.tif *.tiff'), ('所有文件', '*.*')])
        self.add_sources(files)

    def add_sources(self, files):
        for file in files:
            source = str(Path(file).resolve())
            if source not in self.sources:
                self.sources.append(source)
                self.selections[source] = self.badge.get() or None
        self.update_list()
        if self.sources:
            self.file_list.selection_set(0)
            self.select_file()
            if not self.output.get():
                self.output.set(str(Path(self.sources[0]).parent / '卡图输出'))
        self.status.set(f'已添加 {len(self.sources)} 张截图。')

    def update_list(self):
        current = self.file_list.curselection()
        self.file_list.delete(0, 'end')
        for source in self.sources:
            key = self.selections[source]
            name = BADGE_BY_ID[key]['label'] if key else '无角标'
            self.file_list.insert('end', f'{Path(source).name}  [{name}]')
        if current and current[0] < len(self.sources):
            self.file_list.selection_set(current[0])

    def select_file(self, event=None):
        source = self.current_source()
        if source:
            self.badge.set(self.selections[source] or '')
        self.refresh_preview()

    def remove_file(self):
        source = self.current_source()
        if source:
            index = self.sources.index(source)
            self.sources.remove(source)
            self.selections.pop(source)
            self.file_list.selection_clear(0, 'end')
            self.update_list()
            if self.sources:
                self.file_list.selection_set(min(index, len(self.sources)-1))
                self.select_file()
            else:
                self.refresh_preview()

    def choose_badge(self, key):
        self.badge.set(key)
        self.badge_changed()

    def badge_changed(self):
        source = self.current_source()
        if source:
            self.selections[source] = self.badge.get() or None
            self.update_list()
        self.refresh_preview()

    def apply_all(self):
        for source in self.sources:
            self.selections[source] = self.badge.get() or None
        self.update_list()
        self.refresh_preview()
        self.status.set(f'已为 {len(self.sources)} 张截图应用当前角标。')

    def refresh_preview(self):
        from PIL import ImageTk
        self.preview.delete('all')
        source = self.current_source()
        width, height = self.preview.winfo_width(), self.preview.winfo_height()
        if not source:
            self.preview.create_text(width//2, height//2, text='添加截图，在这里预览卡图',
                                     fill='#666666', font=('Microsoft YaHei UI', 12))
            return
        if width < 20 or height < 20:
            return
        try:
            image = compose(source, self.selections[source], self.layout_key())
            image.thumbnail((width-16, height-16), Image.Resampling.LANCZOS)
            background = Image.new('RGBA', image.size, '#eeeeee')
            background.alpha_composite(image)
            self.preview_photo = ImageTk.PhotoImage(background, master=self.root)
            self.preview.create_image(width//2, height//2, image=self.preview_photo)
        except Exception as exc:
            self.status.set(f'无法预览 {Path(source).name}：{exc}')

    def choose_output(self):
        from tkinter import filedialog
        folder = filedialog.askdirectory(parent=self.root, title='选择输出文件夹')
        if folder:
            self.output.set(folder)

    def export(self):
        from tkinter import messagebox
        if not self.sources:
            messagebox.showinfo('请先添加截图', '点击“添加截图”选择需要制作的图片。', parent=self.root)
            return
        if not self.output.get().strip():
            self.choose_output()
            if not self.output.get().strip():
                return
        self.export_button.configure(state='disabled')
        self.status.set('正在导出卡图…')
        self.root.update_idletasks()
        try:
            folder = Path(self.output.get().strip())
            count, errors = batch(self.sources, folder, layout=self.layout_key(), selections=self.selections)
            self.status.set(f'完成：{count} 张成功，{len(errors)} 张失败。输出：{folder}')
            text = f'已输出 {count} 张 1000×760 PNG 卡图。\n\n{folder}'
            if errors:
                messagebox.showwarning('部分完成', text+'\n\n失败：\n'+'\n'.join(errors[:10]), parent=self.root)
            else:
                messagebox.showinfo('处理完成', text, parent=self.root)
        except Exception as exc:
            messagebox.showerror('导出失败', str(exc), parent=self.root)
        finally:
            self.export_button.configure(state='normal')


def gui():
    import tkinter as tk
    root = tk.Tk()
    CardArtApp(root)
    root.mainloop()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('images', nargs='*', type=Path)
    parser.add_argument('--output', type=Path, help='命令行批量输出目录')
    parser.add_argument('--badge', choices=list(BADGE_BY_ID), help='角标：经略使/R9/折棒/首播版')
    parser.add_argument('--layout', choices=['height', 'resize'], default='height', help='height：错位合成（默认）；resize：仅缩放')
    args = parser.parse_args()
    if not args.images:
        gui()
    else:
        if not args.output:
            parser.error('命令行模式需要 --output 输出目录')
        count, errors = batch(args.images, args.output, args.badge, args.layout)
        print(f'Exported {count}; failed {len(errors)}.')
        for error in errors:
            print(error, file=sys.stderr)
        sys.exit(1 if errors else 0)
