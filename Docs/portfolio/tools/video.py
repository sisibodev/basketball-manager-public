import glob, os, subprocess, sys
from PIL import Image, ImageDraw, ImageFont
import imageio_ffmpeg

S = os.path.dirname(os.path.abspath(__file__))
SHOTS = os.path.join(S, "out")
WORK = os.path.join(S, "out", "video-frames")
OUT = sys.argv[1]
os.makedirs(WORK, exist_ok=True)
for f in glob.glob(os.path.join(WORK, "*.png")):
    os.remove(f)

BOLD = "C:/Windows/Fonts/malgunbd.ttf"
REG = "C:/Windows/Fonts/malgun.ttf"
GOLD, CREAM, DARK = (242, 193, 78), (245, 236, 222), (59, 42, 30)
W, H = 1920, 1080


def font(path, size):
    return ImageFont.truetype(path, size)


def caption(im, text):
    im = im.copy()
    band = Image.new("RGBA", (W, 120), (20, 14, 10, 215))
    im.paste(band, (0, H - 120), band)
    d = ImageDraw.Draw(im)
    f = font(BOLD, 44)
    tw = d.textlength(text, font=f)
    d.text(((W - tw) / 2, H - 92), text, font=f, fill=CREAM)
    return im


def card(title, sub=None):
    im = Image.new("RGB", (W, H), DARK)
    d = ImageDraw.Draw(im)
    f1 = font(BOLD, 96 if sub else 72)
    tw = d.textlength(title, font=f1)
    d.text(((W - tw) / 2, 420 if sub else 470), title, font=f1, fill=GOLD)
    if sub:
        f2 = font(REG, 46)
        sw = d.textlength(sub, font=f2)
        d.text(((W - sw) / 2, 580), sub, font=f2, fill=CREAM)
    return im


entries = []   # (path, seconds)


def add(im, seconds):
    p = os.path.join(WORK, f"{len(entries):04d}.png")
    im.save(p)
    entries.append((p, seconds))


def shot(name, text, seconds=3.0):
    add(caption(Image.open(os.path.join(SHOTS, name)).convert("RGB"), text), seconds)


def zoom(im, box):
    # box 영역만 잘라 화면 높이에 맞춰 키우고 양옆은 어둡게
    part = im.crop(box)
    h = H - 120
    part = part.resize((round(part.width * h / part.height), h), Image.LANCZOS)
    out = Image.new("RGB", (W, H), DARK)
    out.paste(part, ((W - part.width) // 2, 0))
    return out


def seq(pattern, text, box=None):
    for f in sorted(glob.glob(os.path.join(SHOTS, pattern))):
        im = Image.open(f).convert("RGB")
        add(caption(zoom(im, box) if box else im, text), 0.1)


add(card("농구 선수 매니저", "Unity 6 · C# · 1인 개발 + AI 협업"), 3.0)
shot("title.png", "내 선수 한 명으로 드래프트부터 은퇴까지")
shot("home.png", "훈련 3칸을 골라 능력치를 키웁니다", 3.5)
seq("vid/play_*.png", "10명의 좌표를 0.5초마다 계산하는 위치 기반 시뮬 · 유틸리티 AI")
add(card("탑뷰로 재현할 수 있는 기술", "선수 움직임으로 보이는 것만 골라 구현을 요청"), 2.5)
for name, label in [("stepback", "스텝백 — 뒤로 물러나 공간 만들기"), ("hook", "훅슛 — 골밑에서 몸을 돌려"),
                    ("eurostep", "유로스텝 — 좌우로 엇갈려 수비 피하기"), ("spin", "스핀 무브 — 수비를 등지고 돌아 제치기 (0.5배속 확대)"),
                    ("turnaround", "턴어라운드 점퍼 — 등지고 돌아서 슛")]:
    seq(f"fx/{name}_*.png", label, (900, 470, 1300, 830) if name == "spin" else None)
shot("highlights.png", "같은 좌표 기록으로 내 장면만 다시 보기")
shot("result.png", "경기 결과 · 박스 스코어 · 수훈 선수")
shot("offer.png", "FA 계약 오퍼 비교")
shot("awards.png", "시즌 시상식")
shot("retirement.png", "은퇴식 · 영구결번")
add(card("테스트 2,000개 이상", "작업 중엔 바꾼 곳만 · 배포 빌드 때 전체 테스트"), 3.5)
add(card("지인 배포 29회", "자체 런처 · 바뀐 파일만 받기 200MB → 0.6MB"), 3.5)
add(card("사람이 방향을 정하고", "AI가 구현과 근거 수치를 냅니다"), 3.5)
add(card("농구 선수 매니저", "2026 · 포트폴리오"), 2.5)

lst = os.path.join(WORK, "list.txt")
with open(lst, "w", encoding="utf-8") as fh:
    for p, sec in entries:
        fh.write(f"file '{p.replace(os.sep, '/')}'\nduration {sec}\n")
    fh.write(f"file '{entries[-1][0].replace(os.sep, '/')}'\n")
ff = imageio_ffmpeg.get_ffmpeg_exe()
subprocess.run([ff, "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", lst,
                "-vf", "fps=30,format=yuv420p", "-c:v", "libx264", "-crf", "20", "-preset", "slow", OUT], check=True)
print(OUT, sum(s for _, s in entries), "seconds")
