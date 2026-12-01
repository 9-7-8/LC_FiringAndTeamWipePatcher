"""python -I tools/make_icon.py
Draws release/icon.png (256x256) from scratch: separate wires go into a patch, and come out joined together. Needs Pillow."""
import os

from PIL import Image, ImageDraw

BIG = 4  # draw it bigger, then shrink it, so the edges are smooth
SIZE = 256 * BIG
DARK, GRID, WHITE = (10, 12, 17), (22, 26, 34), (232, 238, 244)
WIRES = [((232, 84, 72), 52), ((244, 176, 66), 128), ((92, 168, 244), 204)]
GREEN, PATCH, PAD = (98, 226, 122), (222, 184, 140), (246, 226, 198)

image = Image.new('RGB', (SIZE, SIZE), DARK)
draw = ImageDraw.Draw(image)


def s(*values):
    return [v * BIG for v in values]


def line(points, colour, width):
    points = [tuple(s(*p)) for p in points]
    draw.line(points, fill=colour, width=width * BIG, joint='curve')
    r = width * BIG / 2
    for x, y in (points[0], points[-1]):
        draw.ellipse((x - r, y - r, x + r, y + r), fill=colour)


for at in range(0, 257, 32):
    draw.line(s(at, 0, at, 256), fill=GRID, width=BIG)
    draw.line(s(0, at, 256, at), fill=GRID, width=BIG)

# three wires that don't meet, and one that comes out
for colour, y in WIRES:
    line([(20, y), (58, y), (104, 128 + (y - 128) * 0.35)], colour, 13)
line([(152, 128), (236, 128)], GREEN, 17)
draw.polygon([tuple(s(*p)) for p in ((222, 100), (250, 128), (222, 156))], fill=GREEN)

# the patch, tilted: a sticking plaster with a pad in the middle
layer = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
p = ImageDraw.Draw(layer)
p.rounded_rectangle(s(62, 96, 194, 160), radius=32 * BIG, fill=PATCH + (255,), outline=DARK + (255,), width=5 * BIG)
p.rounded_rectangle(s(102, 99, 154, 157), radius=6 * BIG, fill=PAD + (255,))
for x in (114, 128, 142):
    for y in (114, 128, 142):
        p.ellipse(s(x - 3, y - 3, x + 3, y + 3), fill=PATCH + (255,))
for x in (78, 89, 167, 178):
    for y in (119, 137):
        p.ellipse(s(x - 2.5, y - 2.5, x + 2.5, y + 2.5), fill=(168, 128, 90, 255))
layer = layer.rotate(58, resample=Image.BICUBIC, center=(SIZE / 2, SIZE / 2))
image.paste(layer, (0, 0), layer)

out = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'release', 'icon.png')
os.makedirs(os.path.dirname(out), exist_ok=True)
image.resize((256, 256), Image.LANCZOS).save(out)
print('saved', out)
