# 기술별 GIF: 기술이 나온 하프코트만 잘라 키우고 아래에 기술 이름을 붙인다
#   python tools/skills.py <프레임 폴더> <출력 폴더>
#   프레임: <폴더>/<기술>_000.png … (shot.sh fx/<기술> -player traceword -fxWord <PlayWord> -frames 40 -frameStep 0.1 -frameLead 2.0)
import glob, os, sys
from PIL import Image, ImageDraw, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
RIGHT, LEFT = (640, 140, 1300, 860), (20, 140, 680, 860)   # 1920x1080 화면에서 오른쪽 · 왼쪽 하프코트
SPIN = (900, 470, 1300, 830)   # 스핀은 경로가 2피트만 휘어 선수 둘레만 크게 (0.05초 간격으로 찍어 0.5배속)
SKILLS = [   # (파일 이름, 자막, 하프코트)
    ("stepback", "스텝백 — 뒤로 물러나 슛 공간 만들기", RIGHT),
    ("hook", "훅슛 — 골밑에서 몸을 돌려 한 손으로", RIGHT),
    ("eurostep", "유로스텝 — 좌우로 엇갈려 수비 피하기", RIGHT),
    ("spin", "스핀 무브 — 수비를 돌아 제치기 (0.5배속)", SPIN),
    ("turnaround", "턴어라운드 점퍼 — 등지고 돌아서 슛", LEFT),
]
WIDTH, BAND, FPS, COLORS = 480, 56, 10, 96
SMALL = 360   # 다섯 기술을 이은 GIF는 이 폭으로 줄인다
FONT = ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 22)


def frames(name, label, box):
    out = []
    for f in sorted(glob.glob(os.path.join(SRC, f"{name}_*.png"))):
        im = Image.open(f).convert("RGB").crop(box)
        im = im.resize((WIDTH, round(im.height * WIDTH / im.width)), Image.LANCZOS)
        canvas = Image.new("RGB", (WIDTH, im.height + BAND), (28, 20, 14))
        canvas.paste(im, (0, 0))
        d = ImageDraw.Draw(canvas)
        tw = d.textlength(label, font=FONT)
        d.text(((WIDTH - tw) / 2, im.height + 13), label, font=FONT, fill=(245, 236, 222))
        out.append(canvas)
    return out


def save(fs, path):
    pal = [f.quantize(colors=COLORS, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in fs]
    pal[0].save(path, save_all=True, append_images=pal[1:], duration=int(1000 / FPS), loop=0, optimize=True)
    print(path, len(fs), "frames", os.path.getsize(path) // 1024, "KB")


os.makedirs(OUT, exist_ok=True)
everything = []
for name, label, box in SKILLS:
    fs = frames(name, label, box)
    if not fs:
        print("no frames:", name)
        continue
    save(fs, os.path.join(OUT, f"skill-{name}.gif"))
    everything += fs + [fs[-1]] * 5   # 기술 사이에 0.5초 멈춤
if everything:
    small = [f.resize((SMALL, round(f.height * SMALL / f.width)), Image.LANCZOS) for f in everything]
    save(small, os.path.join(OUT, "skill-moves.gif"))
