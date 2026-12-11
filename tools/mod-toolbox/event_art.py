"""事件图制作：复用事件 PSD 当前图层的水平蒙版，不依赖 Photoshop。"""
from pathlib import Path
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
from PIL import Image, ImageOps, ImageTk

MASK_PATH = Path(__file__).resolve().parent / 'assets/event-gradient.png'
CANVAS = (3440, 1616)


def compose(source, gradient=True, size=CANVAS):
    with Image.open(source) as original:
        image = ImageOps.exif_transpose(original).convert('RGBA')
        image = ImageOps.fit(image, size, method=Image.Resampling.LANCZOS, centering=(.5, .5))
    background = Image.new('RGB', size, 'black')
    background.paste(image, (0, 0), image.getchannel('A'))
    if gradient:
        with Image.open(MASK_PATH) as mask:
            # 蒙版纵向只有约 1/255 的抖动差异，复用中线避免引入无意义噪点。
            alpha = mask.convert('L').resize(size, Image.Resampling.BILINEAR)
        background = Image.composite(background, Image.new('RGB', size, 'black'), alpha)
    return background


def batch(sources, folder, gradient=True):
    """同名自动编号；单张失败继续处理。"""
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    count, errors = 0, []
    for source in sources:
        source = Path(source)
        try:
            stem = source.stem + '_event'
            destination = folder / (stem + '.png')
            number = 2
            while destination.exists() or destination.resolve() == source.resolve():
                destination = folder / f'{stem}_{number}.png'
                number += 1
            compose(source, gradient).save(destination, 'PNG')
            count += 1
        except Exception as exc:
            errors.append(f'{source.name}：{exc}')
    return count, errors


class EventArtApp:
    def __init__(self, root, output='', remember=None):
        self.root = root
        self.sources = []
        self.source = None
        self.photo = None
        self.remember = remember
        self.output = tk.StringVar(value=output)
        self.gradient = tk.BooleanVar(value=True)
        self.status = tk.StringVar(value='选择图片后预览。默认复用 PSD 当前显示图层的渐变。')
        bar = ttk.Frame(root, padding=10)
        bar.pack(fill='x')
        ttk.Button(bar, text='添加图片（可多选）…', command=self.choose).pack(side='left')
        ttk.Checkbutton(bar, text='应用 PSD 渐变', variable=self.gradient, command=self.preview).pack(side='left', padx=12)
        ttk.Button(bar, text='导出 PNG…', command=self.export).pack(side='left')
        ttk.Button(bar, text='批量导出全部…', command=self.export_all).pack(side='left', padx=6)
        ttk.Button(bar, text='清空列表', command=self.clear).pack(side='left')
        ttk.Label(root, text='画布 3440 × 1616；保持比例铺满并居中裁剪；黑色背景。', padding=10).pack(anchor='w')
        body = ttk.Frame(root)
        body.pack(fill='both', expand=True)
        self.file_list = tk.Listbox(body, width=24, exportselection=False)
        self.file_list.pack(side='left', fill='y', padx=(10, 0), pady=8)
        self.file_list.bind('<<ListboxSelect>>', self.select)
        self.canvas = tk.Canvas(body, background='#252525', highlightthickness=0)
        self.canvas.pack(fill='both', expand=True, padx=10, pady=8)
        self.canvas.bind('<Configure>', self.on_resize)
        self.pending = None
        ttk.Label(root, textvariable=self.status, wraplength=1000, padding=10).pack(fill='x')

    def choose(self):
        paths = filedialog.askopenfilenames(parent=self.root, title='添加事件插图（可多选）', filetypes=[('图片', '*.png *.jpg *.jpeg *.webp *.bmp'), ('所有文件', '*.*')])
        known = {p.resolve() for p in self.sources}
        for path in paths:
            source = Path(path)
            if source.resolve() not in known:
                self.sources.append(source)
                known.add(source.resolve())
                self.file_list.insert('end', source.name)
        if self.sources and not self.source:
            self.file_list.selection_set(0)
            self.select()

    def select(self, _event=None):
        selection = self.file_list.curselection()
        if selection:
            self.source = self.sources[selection[0]]
            self.preview()

    def clear(self):
        self.sources.clear()
        self.source = None
        self.file_list.delete(0, 'end')
        self.canvas.delete('all')
        self.photo = None
        self.status.set('已清空图片列表。')

    def export_all(self):
        if not self.sources:
            messagebox.showinfo('事件图制作', '请先添加图片。', parent=self.root)
            return
        initial = Path(self.output.get()) if self.output.get() else self.sources[0].parent
        while not initial.is_dir() and initial != initial.parent:
            initial = initial.parent
        folder = filedialog.askdirectory(parent=self.root, title='选择批量导出目录', initialdir=str(initial))
        if not folder:
            return
        self.output.set(folder)
        if self.remember:
            self.remember(folder)
        count, errors = batch(self.sources, folder, self.gradient.get())
        self.status.set(f'批量导出完成：成功 {count} 张，失败 {len(errors)} 张。目录：{folder}')
        if errors:
            messagebox.showwarning('部分图片导出失败', '\n'.join(errors), parent=self.root)

    def on_resize(self, _event=None):
        if self.pending:
            self.root.after_cancel(self.pending)
        self.pending = self.root.after(100, self.preview)

    def preview(self):
        self.pending = None
        if not self.source:
            return
        try:
            width = max(1, self.canvas.winfo_width() - 20)
            height = max(1, self.canvas.winfo_height() - 20)
            scale = min(width / CANVAS[0], height / CANVAS[1])
            size = (max(1, round(CANVAS[0] * scale)), max(1, round(CANVAS[1] * scale)))
            result = compose(self.source, self.gradient.get(), size)
            self.photo = ImageTk.PhotoImage(result, master=self.root)
            self.canvas.delete('all')
            self.canvas.create_image(self.canvas.winfo_width()/2, self.canvas.winfo_height()/2, image=self.photo)
            self.status.set(f'{self.source.name} ｜ {"PSD 渐变" if self.gradient.get() else "无渐变"} ｜ 导出 3440 × 1616 PNG')
        except Exception as exc:
            self.status.set('预览失败：' + str(exc))

    def export(self):
        if not self.source:
            messagebox.showinfo('事件图制作', '请先选择图片。', parent=self.root)
            return
        initial = Path(self.output.get()) if self.output.get() else self.source.parent
        while not initial.is_dir() and initial != initial.parent:
            initial = initial.parent
        path = filedialog.asksaveasfilename(parent=self.root, title='导出事件插图', initialdir=str(initial), initialfile=self.source.stem + '_event.png', defaultextension='.png', filetypes=[('PNG 图片', '*.png')])
        if not path:
            return
        if Path(path).resolve() == self.source.resolve():
            messagebox.showerror('无法导出', '请选择其他名称，保留原始图片。', parent=self.root)
            return
        try:
            compose(self.source, self.gradient.get()).save(path, 'PNG')
            self.output.set(str(Path(path).parent))
            if self.remember:
                self.remember(self.output.get())
            self.status.set('已导出：' + path)
        except Exception as exc:
            messagebox.showerror('导出失败', str(exc), parent=self.root)
