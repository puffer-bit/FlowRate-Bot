"""Build the FlowRate Bot identity kit without changing application resources."""
import os
import re
from pathlib import Path
import xml.etree.ElementTree as ET

import resvg_py
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont
from PIL import Image

ROOT = Path(__file__).resolve().parent
SVG = ROOT / 'svg'
PNG = ROOT / 'png'
PURPLE = '#6C63FF'
DARK = '#232323'

# The robot head of the client's bot account icon (Icons/Users/BotIcon.svg): a rounded square head
# with two round eyes and two antennae, wearing the FlowRate headphones. The ear cups take the place
# of the side ears. The antennae keep the client's base, slant and weight relative to the head; they are a little longer so their tips clear the headband.
BAND = 'M101 281V236C101 150 170 90 256 90S411 150 411 236V281'
CUPS = (dict(x=72, y=240, width=58, height=146, rx=27), dict(x=382, y=240, width=58, height=146, rx=27))
ANTENNAE = 'M212 140L172 80M300 140L340 80'
HEAD = dict(x=146, y=140, width=220, height=246, rx=58)
EYES = (dict(x=195.3, y=226.7, width=48, height=48, rx=24), dict(x=268.7, y=226.7, width=48, height=48, rx=24))
CENTER = 'translate(0 29.5)'


def rect(values, **style):
    attrs = {**values, **style}
    return '<rect ' + ' '.join(f'{k}="{v}"' for k, v in attrs.items()) + '/>'


def antennae(color):
    return f'<path d="{ANTENNAE}" fill="none" stroke="{color}" stroke-width="26" stroke-linecap="round"/>'


def headphones(color):
    return (f'<path d="{BAND}" fill="none" stroke="{color}" stroke-width="30" stroke-linecap="round"/>'
            + ''.join(rect(cup, fill=color) for cup in CUPS))


def robot(app=False):
    head, phones, eyes = ('#FFFFFF', '#E2DFFF', PURPLE) if app else (PURPLE, PURPLE, '#FFFFFF')
    return (f'<g transform="{CENTER}">' + antennae(head) + headphones(phones) + rect(HEAD, fill=head)
            + ''.join(rect(eye, fill=eyes) for eye in EYES) + '</g>')


def monochrome(color):
    outline = dict(x=156, y=150, width=200, height=226, rx=48)
    return (f'<g transform="{CENTER}">' + antennae(color) + headphones(color)
            + rect(outline, fill='none', stroke=color, **{'stroke-width': '20'})
            + ''.join(rect(eye, fill=color) for eye in EYES) + '</g>')


def tray(color):
    # The same robot on a 32 px grid, with wider gaps and heavier lines for native tray sizes.
    return (f'<g transform="translate(0 2.5)">'
            f'<path d="M13.17 9L9.44 3.4M18.83 9L22.56 3.4" fill="none" stroke="{color}" stroke-width="1.8" stroke-linecap="round"/>'
            f'<path d="M5 16V14C5 7.9 9.9 3 16 3S27 7.9 27 14V16" fill="none" '
            f'stroke="{color}" stroke-width="2.2" stroke-linecap="round"/>'
            f'<rect x="3" y="14.5" width="4" height="10" rx="2" fill="{color}"/>'
            f'<rect x="25" y="14.5" width="4" height="10" rx="2" fill="{color}"/>'
            f'<rect x="9.6" y="9.4" width="12.8" height="15.1" rx="3.4" fill="none" stroke="{color}" stroke-width="1.8"/>'
            f'<rect x="12.57" y="14.4" width="2.6" height="2.6" rx="1.3" fill="{color}"/>'
            f'<rect x="16.83" y="14.4" width="2.6" height="2.6" rx="1.3" fill="{color}"/></g>')


def flatten_svg(body):
    """Export absolute paths only, including embedded comparison-sheet SVGs."""
    token = re.compile(r'[A-Za-z]|[-+]?(?:\d*\.\d+|\d+\.?)(?:[eE][-+]?\d+)?')
    def number(value):
        return f'{value:.5f}'.rstrip('0').rstrip('.') if value else '0'
    def transformed_path(data, scale, tx, ty):
        parts = token.findall(data)
        output = []
        command = None
        i = 0
        counts = {'M':2, 'L':2, 'H':1, 'V':1, 'C':6, 'S':4, 'Q':4, 'T':2}
        while i < len(parts):
            if parts[i].isalpha():
                command = parts[i]
                i += 1
            if command == 'Z' or command == 'z':
                output.append('Z')
                command = None
                continue
            if command not in counts:
                raise ValueError(f'Unsupported SVG command: {command}')
            n = counts[command]
            values = [float(x) for x in parts[i:i+n]]
            if len(values) != n:
                raise ValueError('Incomplete SVG path')
            i += n
            if command == 'H': values = [values[0]*scale+tx]
            elif command == 'V': values = [values[0]*scale+ty]
            else: values = [x*scale+(tx if j%2 == 0 else ty) for j,x in enumerate(values)]
            output.append(command+' '.join(number(x) for x in values))
            if command == 'M': command = 'L'
        return ' '.join(output)
    paths = []
    presentation = ('fill','stroke','stroke-width','stroke-linecap','stroke-linejoin','fill-rule','opacity','fill-opacity','stroke-opacity')
    def walk(node, scale=1, tx=0, ty=0, inherited=None):
        style = dict(inherited or {'fill':'#000000', 'stroke':'none'})
        for k in presentation:
            if k in node.attrib: style[k] = node.get(k)
        for op,args in re.findall(r'(translate|scale)\(([^)]+)\)',node.get('transform','')):
            values = [float(x) for x in re.split(r'[,\s]+',args.strip())]
            if op == 'translate':
                tx += scale*values[0]
                ty += scale*(values[1] if len(values)>1 else 0)
            else:
                if len(values)>1 and values[0] != values[1]: raise ValueError('Nonuniform scale')
                scale *= values[0]
        tag = node.tag.split('}')[-1]
        if tag == 'title': return
        if tag == 'svg':
            vx,vy,vw,vh = [float(v) for v in node.get('viewBox').split()]
            width,height = float(node.get('width')),float(node.get('height'))
            fit = min(width/vw,height/vh)
            tx += scale*(float(node.get('x','0'))+(width-vw*fit)/2-vx*fit)
            ty += scale*(float(node.get('y','0'))+(height-vh*fit)/2-vy*fit)
            scale *= fit
        if tag in ('g','svg'):
            for child in node: walk(child,scale,tx,ty,style)
            return
        if tag == 'rect':
            x,y,w,h,r = [float(node.get(k,'0')) for k in ('x','y','width','height','rx')]
            r = min(r,w/2,h/2)
            data = (f'M{x+r} {y}H{x+w-r}C{x+w-r+r*0.55228475} {y} {x+w} {y+r-r*0.55228475} {x+w} {y+r}V{y+h-r}'
                    f'C{x+w} {y+h-r+r*0.55228475} {x+w-r+r*0.55228475} {y+h} {x+w-r} {y+h}H{x+r}C{x+r-r*0.55228475} {y+h} {x} {y+h-r+r*0.55228475} {x} {y+h-r}'
                    f'V{y+r}C{x} {y+r-r*0.55228475} {x+r-r*0.55228475} {y} {x+r} {y}Z')
        elif tag == 'path': data = node.get('d')
        else: raise ValueError(f'Unsupported SVG shape: {tag}')
        if 'stroke-width' in style: style['stroke-width'] = number(float(style['stroke-width'])*scale)
        paths.append(ET.tostring(ET.Element('path',{'d':transformed_path(data,scale,tx,ty),**style}),encoding='unicode'))
    walk(ET.fromstring('<g>'+body+'</g>'))
    return ''.join(paths)


def document(body, width=512, height=512, title='FlowRate Bot'):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" '
            f'viewBox="0 0 {width} {height}"><title>{title}</title>{flatten_svg(body)}</svg>\n')


def font_path():
    """Noto Sans Bold, used only to outline the wordmark lettering."""
    candidates = [os.environ.get('FLOWRATE_WORDMARK_FONT', ''),
                  ROOT.parents[3] / 'FlowRate-Client/src/Client/Client.Avalonia.Assets/Fonts/NotoSans/NotoSans-Bold.ttf',
                  '/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf',
                  '/usr/share/fonts/noto/NotoSans-Bold.ttf',
                  Path.home() / 'Library/Fonts/NotoSans-Bold.ttf']
    for candidate in candidates:
        if candidate and Path(candidate).is_file():
            return Path(candidate)
    raise FileNotFoundError('Noto Sans Bold not found; set FLOWRATE_WORDMARK_FONT to NotoSans-Bold.ttf')


FONT = None


def text_path(text, size, x, baseline, color, centered=False):
    global FONT
    FONT = FONT or TTFont(font_path())
    glyphs, cmap = FONT.getGlyphSet(), FONT.getBestCmap()
    scale = size / FONT['head'].unitsPerEm
    names = [cmap[ord(ch)] for ch in text]
    if centered:
        x -= sum(glyphs[n].width for n in names) * scale / 2
    pen = SVGPathPen(glyphs, ntos=lambda v: f'{v:.3f}')
    for name in names:
        glyphs[name].draw(TransformPen(pen, (scale, 0, 0, -scale, x, baseline)))
        x += glyphs[name].width * scale
    return f'<path fill="{color}" d="{pen.getCommands()}"/>'


def save(name, body, width=512, height=512):
    path = SVG / f'{name}.svg'
    path.write_text(document(body, width, height), encoding='utf-8')
    ET.parse(path)
    return path


def render(path, width, height=None, destination=None):
    height = height or width
    target = destination or PNG / f'{path.stem}-{width}.png'
    target.write_bytes(bytes(resvg_py.svg_to_bytes(svg_path=str(path), width=width, height=height)))
    with Image.open(target) as image:
        assert image.size == (width, height), (target, image.size)
    return target


def embed(name, x, y, width, height, prefix):
    element = ET.parse(SVG / f'{name}.svg').getroot()
    body = ''.join(ET.tostring(child, encoding='unicode') for child in element
                   if not child.tag.endswith('title'))
    return (f'<svg x="{x}" y="{y}" width="{width}" height="{height}" '
            f'viewBox="{element.get("viewBox")}">{body}</svg>')


def android_vector(body):
    """Convert our path/rect artwork to a native vector with Android's adaptive safe area."""
    android_ns = 'http://schemas.android.com/apk/res/android'
    def attrs(values):
        return ' '.join(f'android:{key}="{value}"' for key, value in values.items())
    def convert(node):
        tag = node.tag.split('}')[-1]
        if tag == 'g':
            values = {}
            for op, args in re.findall(r'(translate|scale)\(([^)]+)\)', node.get('transform', '')):
                numbers = [float(n) for n in re.split(r'[,\s]+', args.strip())]
                if op == 'translate':
                    values.update(translateX=numbers[0], translateY=numbers[1] if len(numbers) > 1 else 0)
                else:
                    values.update(scaleX=numbers[0], scaleY=numbers[1] if len(numbers) > 1 else numbers[0])
            return f'<group {attrs(values)}>' + ''.join(convert(c) for c in node) + '</group>'
        if tag not in ('path', 'rect'):
            raise ValueError(f'Unsupported vector shape: {tag}')
        d = node.get('d')
        if tag == 'rect':
            x, y, w, h, r = [float(node.get(k, '0')) for k in ('x', 'y', 'width', 'height', 'rx')]
            d = (f'M{x+r} {y}H{x+w-r}C{x+w-r+r*0.55228475} {y} {x+w} {y+r-r*0.55228475} {x+w} {y+r}V{y+h-r}'
                 f'C{x+w} {y+h-r+r*0.55228475} {x+w-r+r*0.55228475} {y+h} {x+w-r} {y+h}H{x+r}C{x+r-r*0.55228475} {y+h} {x} {y+h-r+r*0.55228475} {x} {y+h-r}'
                 f'V{y+r}C{x} {y+r-r*0.55228475} {x+r-r*0.55228475} {y} {x+r} {y}Z')
        values = {'pathData': d}
        for source, target, default in (('fill', 'fillColor', '#000000'), ('stroke', 'strokeColor', 'none')):
            color = node.get(source, default)
            # The only inherited fill is on logo groups; pass it explicitly below.
            values[target] = '#00000000' if color == 'none' else '#FF' + color.lstrip('#')
        for source, target in (('stroke-width', 'strokeWidth'), ('stroke-linecap', 'strokeLineCap'), ('stroke-linejoin', 'strokeLineJoin')):
            if node.get(source): values[target] = node.get(source)
        if node.get('fill-rule') == 'evenodd': values['fillType'] = 'evenOdd'
        return '<path ' + attrs(values) + '/>'
    tree = ET.fromstring('<g>' + body + '</g>')
    def explicit_fills(node, inherited='#000000'):
        fill = node.get('fill', inherited)
        if node.tag.split('}')[-1] in ('path', 'rect') and 'fill' not in node.attrib:
            node.set('fill', fill)
        for child in node: explicit_fills(child, fill)
    explicit_fills(tree)
    return (f'<vector xmlns:android="{android_ns}" android:width="108dp" android:height="108dp" '
            'android:viewportWidth="768" android:viewportHeight="768">'
            '<group android:translateX="128" android:translateY="128">' + convert(tree) + '</group></vector>\n')


def main():
    SVG.mkdir(exist_ok=True)
    PNG.mkdir(exist_ok=True)
    app_sizes = (16, 24, 32, 48, 64, 128, 256, 512, 1024)
    for name, radius in (('app-icon', 112), ('app-icon-square', 0)):
        path = save(name, f'<rect width="512" height="512" rx="{radius}" fill="{PURPLE}"/>' + robot(True))
        for size in app_sizes if radius else (1024,): render(path, size)
    for name, color in (('purple', PURPLE), ('white', '#FFFFFF'), ('dark', DARK)):
        path = save(f'mark-{name}', robot() if name == 'purple' else monochrome(color))
        for size in (64, 128, 256, 512): render(path, size)
        path = save(f'tray-{name}', tray(color), 32, 32)
        for size in (16, 20, 24, 32, 48): render(path, size)
    favicon = save('favicon', '<rect width="32" height="32" rx="7" fill="' + PURPLE + '"/>'
                   + '<g transform="translate(2 2) scale(0.875)">' + tray('#FFFFFF') + '</g>', 32, 32)
    for size in (16, 32, 48): render(favicon, size)
    for name, color in (('light', DARK), ('dark', '#FFFFFF')):
        # The icon itself has no caption; the horizontal logo names the product.
        body = '<g transform="scale(0.5)">' + robot() + '</g>'
        body += text_path('FlowRate', 110, 274, 132, color)
        body += text_path('BOT', 43, 280, 199, PURPLE if name == 'light' else '#B8B3FF')
        path = save(f'wordmark-on-{name}', body, 850, 256)
        render(path, 1700, 512)
    Image.open(PNG / 'app-icon-256.png').save(ROOT / 'flowrate.ico', sizes=[(s,s) for s in (16,24,32,48,64,128,256)])
    Image.open(PNG / 'favicon-48.png').save(ROOT / 'favicon.ico', sizes=[(s,s) for s in (16,32,48)])
    android = ROOT / 'Android'
    for folder in ('drawable', 'values', 'mipmap-anydpi-v26', 'mipmap-anydpi-v33'):
        (android / folder).mkdir(parents=True, exist_ok=True)
    (android / 'drawable/ic_launcher_foreground.xml').write_text(android_vector(robot(True)))
    (android / 'values/icon_colors.xml').write_text('<resources><color name="flowrate_icon_background">#FF6C63FF</color></resources>\n')
    for version in (26, 33):
        mono = '<monochrome>' + android_vector(monochrome('#FFFFFF')) + '</monochrome>' if version == 33 else ''
        (android / f'mipmap-anydpi-v{version}/ic_launcher.xml').write_text(
            '<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">'
            '<background android:drawable="@color/flowrate_icon_background"/>'
            '<foreground android:drawable="@drawable/ic_launcher_foreground"/>' + mono + '</adaptive-icon>\n')
    for density, size in (('mdpi',48),('hdpi',72),('xhdpi',96),('xxhdpi',144),('xxxhdpi',192)):
        folder = android / f'mipmap-{density}'
        folder.mkdir(exist_ok=True)
        render(SVG / 'app-icon-square.svg', size, destination=folder / 'ic_launcher.png')
    board = ('<rect width="1200" height="900" fill="#F5F4F8"/>'
             '<rect x="610" y="90" width="550" height="770" rx="24" fill="#232323"/>')
    board += text_path('FlowRate Bot', 30, 40, 56, DARK)
    for name, x, y, size in (('app-icon',40,110,240),('mark-purple',330,110,240),('mark-white',650,110,240),('app-icon-square',930,140,180)):
        board += embed(name,x,y,size,size,name)
    board += text_path('Tray: 16 / 24 / 32 / 48 px',21,40,470,DARK)
    for i, size in enumerate((16,24,32,48)):
        board += embed('tray-purple',40+i*95,398,size,size,f'light{i}')
        board += embed('tray-white',650+i*95,398,size,size,f'dark{i}')
    board += embed('wordmark-on-light',35,530,535,161,'wordlight')
    board += embed('wordmark-on-dark',630,530,510,154,'worddark')
    board += embed('favicon',40,750,64,64,'fav')
    board += text_path('Favicon',21,126,790,DARK)
    preview = ROOT / 'preview.svg'
    preview.write_text(document(board,1200,900,'FlowRate Bot selected robot in headphones'))
    render(preview,1200,900,ROOT / 'preview.png')
    for path in ROOT.rglob('*.svg'):
        ET.parse(path)
        content = path.read_text()
        assert 'currentColor' not in content and '<mask' not in content and '<clipPath' not in content, path
    for path in android.rglob('*.xml'): ET.parse(path)
    for path in ROOT.rglob('*.png'):
        with Image.open(path) as image: image.verify()
    assert Image.open(ROOT / 'flowrate.ico').ico.sizes() == {(s,s) for s in (16,24,32,48,64,128,256)}
    assert Image.open(ROOT / 'favicon.ico').ico.sizes() == {(s,s) for s in (16,32,48)}
    print(f'Validated {len(list(ROOT.rglob("*.svg")))} SVG, {len(list(ROOT.rglob("*.png")))} PNG, two ICO, and Android XML.')


if __name__ == '__main__':
    main()
