import sys, glob
from PIL import Image
pattern, out = sys.argv[1], sys.argv[2]
box = tuple(int(v) for v in sys.argv[3].split(","))   # crop x0,y0,x1,y1 in 1920x1080
width = int(sys.argv[4]); fps = float(sys.argv[5])
frames = []
for f in sorted(glob.glob(pattern)):
    im = Image.open(f).convert("RGB").crop(box)
    h = round(im.height * width / im.width)
    frames.append(im.resize((width, h), Image.LANCZOS))
pal = [fr.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for fr in frames]
pal[0].save(out, save_all=True, append_images=pal[1:], duration=int(1000 / fps), loop=0, optimize=True)
print(out, len(frames), "frames")
