from PIL import Image
from pathlib import Path

root = Path(__file__).resolve().parent.parent
assets = root / 'src/Panel.Desktop/Assets'
im = Image.open(assets / 'DigitalRCSLogo.png').convert('RGBA')
canvas = Image.new('RGBA', (256, 256), (11, 20, 34, 255))
im.thumbnail((256, 256), Image.Resampling.LANCZOS)
canvas.alpha_composite(im, ((256-im.width)//2, (256-im.height)//2))
canvas.save(assets / 'DigitalRCS.ico', sizes=[(16,16),(32,32),(48,48),(64,64),(128,128),(256,256)])
