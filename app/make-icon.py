# Draws app.ico (needs Pillow): three lyrics lines, the one being sung in green.
from PIL import Image, ImageDraw

S = 1024
image = Image.new('RGBA', (S, S), (0, 0, 0, 0))
draw = ImageDraw.Draw(image)
draw.rounded_rectangle((40, 40, S - 40, S - 40), 220, fill='#121212')
for y, right, color in ((290, 700, '#B3B3B3'), (512, 824, '#1ED760'), (734, 600, '#B3B3B3')):
    draw.rounded_rectangle((200, y - 56, right, y + 56), 56, fill=color)
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
image.save(__file__.replace('make-icon.py', 'app.ico'), sizes=[(s, s) for s in sizes])
