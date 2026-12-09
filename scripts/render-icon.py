import os
import struct
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
MASTER_PATH = os.path.join(ROOT, 'Resources', 'icon-master.png')
ICO_PATH = os.path.join(ROOT, 'Resources', 'icon.ico')
SITE_ICO_PATH = os.path.join(ROOT, 'docs', 'favicon.ico')
S = 512
SS = 2
BG = (19, 19, 23, 255)
LAV = (196, 181, 253, 255)
ICO_SIZES = (16, 32, 48, 256)
TARGETS = [
    ('docs/assets/icon.png', 256),
    ('docs/apple-touch-icon.png', 180),
    ('msix/Assets/Square150x150Logo.png', 150),
    ('msix/Assets/Square44x44Logo.png', 44),
    ('msix/Assets/StoreLogo.png', 50),
    ('msix/Assets/store-icon-300.png', 300),
]


def render_master():
    canvas = S * SS
    img = Image.new('RGBA', (canvas, canvas), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, canvas - 1, canvas - 1], radius=112 * SS, fill=BG)
    d.ellipse([(256 - 150) * SS, (256 - 150) * SS, (256 + 150) * SS, (256 + 150) * SS],
              outline=LAV, width=36 * SS)
    d.ellipse([(256 - 44) * SS, (256 - 44) * SS, (256 + 44) * SS, (256 + 44) * SS], fill=LAV)
    return img.resize((S, S), Image.Resampling.LANCZOS)


def down(img, size):
    return img.resize((size, size), Image.Resampling.LANCZOS)


def probe(master):
    center = master.getpixel((256, 256))
    ring = master.getpixel((256, 124))
    corner = master.getpixel((6, 6))
    print('center', center[:3], 'ring', ring[:3], 'corner_alpha', corner[3])
    for i in range(3):
        assert abs(center[i] - LAV[i]) < 12, center
        assert abs(ring[i] - LAV[i]) < 12, ring
    assert corner[3] == 0


def save_ico(master):
    frames = {s: down(master, s) for s in ICO_SIZES}
    extras = [frames[s] for s in ICO_SIZES if s != 256]
    for path in (ICO_PATH, SITE_ICO_PATH):
        frames[256].save(path, format='ICO',
                         sizes=[(s, s) for s in ICO_SIZES], append_images=extras)


def verify_ico():
    with open(ICO_PATH, 'rb') as f:
        data = f.read()
    reserved, dtype, count = struct.unpack('<HHH', data[:6])
    assert reserved == 0 and dtype == 1, (reserved, dtype)
    print('ico entries:', count)
    assert count == len(ICO_SIZES)
    for i in range(count):
        off = 6 + i * 16
        w, h, _cc, _rs, _planes, _bpp, size, offset = struct.unpack('<BBBBHHII', data[off:off + 16])
        w = w or 256
        h = h or 256
        kind = 'PNG' if data[offset:offset + 4] == b'\x89PNG' else 'DIB'
        print('  %dx%d %dB @%d %s' % (w, h, size, offset, kind))
        assert offset + size <= len(data)


def main():
    master = render_master()
    master.save(MASTER_PATH)
    probe(master)
    save_ico(master)
    verify_ico()
    for rel, size in TARGETS:
        p = os.path.join(ROOT, rel)
        down(master, size).save(p)
        im = Image.open(p)
        print(rel, im.size, im.mode)
        assert im.size == (size, size)
    scratch = r'C:/Users/uitaek/AppData/Local/hermes/cache/scratch'
    down(master, 44).save(os.path.join(scratch, 'final-44px.png'))
    down(master, 16).save(os.path.join(scratch, 'final-16px.png'))
    print('done')


main()