"""Erzeugt das Installationsbild packaging/setup-splash.gif aus packaging/setup-splash.html (T-430).

Aufruf: python -X utf8 scripts/setup-splash.py
Braucht Google Chrome und Pillow. Nach jeder Änderung an der HTML-Datei ausführen und das GIF mit einchecken; die CI baut es nicht.
"""

import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from PIL import Image

PACKAGING = Path(__file__).resolve().parent.parent / "packaging"
SOURCE = PACKAGING / "setup-splash.html"
TARGET = PACKAGING / "setup-splash.gif"
SIZE = (640, 360)
FRAME_MS = 50
FRAMES = 37
# Standzeit des letzten Bilds; ohne Schleifenkennung bleibt es danach stehen.
LAST_FRAME_MS = 10_000


def find_chrome() -> str:
    candidates = [shutil.which("chrome"), shutil.which("google-chrome"), r"C:\Program Files\Google\Chrome\Application\chrome.exe"]
    for candidate in candidates:
        if candidate and Path(candidate).exists():
            return candidate
    sys.exit("Google Chrome nicht gefunden.")


def render_frame(chrome: str, folder: Path, index: int) -> Image.Image:
    target = folder / f"{index:02d}.png"
    url = f"{SOURCE.as_uri()}?t={index * FRAME_MS}"
    # Fenster höher als das Bild: headless zieht je nach Fassung die Höhe der Fensterleiste ab.
    subprocess.run(
        [chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files", "--force-device-scale-factor=1",
         f"--user-data-dir={folder / f'profile-{index}'}", "--virtual-time-budget=1000", f"--window-size={SIZE[0]},{SIZE[1] + 240}",
         f"--screenshot={target}", url],
        check=True, capture_output=True, timeout=60)
    with Image.open(target) as image:
        return image.convert("RGB").crop((0, 0, *SIZE))


def main() -> None:
    chrome = find_chrome()
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder, ThreadPoolExecutor(4) as pool:
        frames = list(pool.map(lambda index: render_frame(chrome, Path(folder), index), range(FRAMES)))

    # Eine gemeinsame Farbtabelle aus dem Endbild, sonst flackern die Flächen.
    palette = frames[-1].quantize(255, method=Image.Quantize.MEDIANCUT)
    images = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
    images[0].save(TARGET, save_all=True, append_images=images[1:], duration=[FRAME_MS] * (FRAMES - 1) + [LAST_FRAME_MS], disposal=1)
    print(f"{TARGET.name}: {TARGET.stat().st_size // 1024} kB, {FRAMES} Bilder")


if __name__ == "__main__":
    main()
