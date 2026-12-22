# Gera as texturas pixeladas do Atacarejo em Assets/Ermo/Textures/Atacarejo.
# Roda com o Python do sistema (precisa de Pillow e numpy):
#   python3 gerar_texturas.py
# Tudo é determinístico (seed fixa). Os modelos (gerar_atacarejo.py) só
# referenciam estes PNGs; para mudar a aparência, mude aqui e rode de novo.

import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from atlas_produtos import ATLAS_H, ATLAS_W, CELL, CELLS, COLUMNS, TEXTURES

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "Textures", "Atacarejo"))
FONT_PATHS = (
    "/usr/share/fonts/TTF/DejaVuSansMono-Bold.ttf",
    "/usr/share/fonts/dejavu/DejaVuSansMono-Bold.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf",
)

RNG = np.random.default_rng(1313)


def hexrgb(value):
    value = value.lstrip("#")
    return np.array([int(value[i : i + 2], 16) for i in (0, 2, 4)], dtype=np.float32)


def flat(size, color):
    if isinstance(color, str):
        color = hexrgb(color)
    return np.tile(np.asarray(color, dtype=np.float32), (size[1], size[0], 1))


def grain(arr, amount, block=1):
    h, w = arr.shape[:2]
    noise = RNG.normal(0.0, amount, (h // block + 1, w // block + 1, 1)).astype(np.float32)
    noise = np.repeat(np.repeat(noise, block, axis=0), block, axis=1)[:h, :w]
    return arr + noise


def to_image(arr):
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")


def font(size):
    for path in FONT_PATHS:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def pixel_text(draw, xy, text, fill, size=9, anchor="la"):
    draw.fontmode = "1"
    draw.text(xy, text, fill=fill, font=font(size), anchor=anchor)


def tileable_blur(arr, passes=1):
    # Suaviza em torno (wrap), mantendo a textura sem emenda.
    for _ in range(passes):
        arr = (
            arr
            + np.roll(arr, 1, 0)
            + np.roll(arr, -1, 0)
            + np.roll(arr, 1, 1)
            + np.roll(arr, -1, 1)
        ) / 5.0
    return arr


def save(name, image):
    os.makedirs(OUT, exist_ok=True)
    image.save(os.path.join(OUT, name), optimize=True)
    print("OK", name, image.size)


# ---------------------------------------------------------------- tileáveis


def tex_concreto():
    # Piso de granilite / mármore bege polido (como na foto de referência).
    s = 128
    arr = flat((s, s), "C9B89E")
    blotch = tileable_blur(grain(np.zeros((s, s, 1), np.float32), 7.5, 12), 3)
    arr = arr + blotch
    arr = grain(arr, 2.2)
    # Grânulos minerais finos do granilite (claros, ocre, cinza e escuros).
    specks = (
        (235, 226, 210),
        (162, 138, 108),
        (124, 114, 100),
        (194, 152, 106),
        (92, 84, 74),
    )
    for _ in range(520):
        x, y = RNG.integers(0, s, 2)
        c = specks[int(RNG.integers(0, len(specks)))]
        arr[y, x] = arr[y, x] * 0.35 + np.array(c, dtype=np.float32) * 0.65
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    # Juntas finas das placas de mármore/granilite (1 m x 1 m -> 2x2 no tile de 2 m).
    for k in (0, 64):
        d.line([(k, 0), (k, s - 1)], fill=(154, 140, 120))
        d.line([(0, k), (s - 1, k)], fill=(154, 140, 120))
        d.line([(k + 1, 0), (k + 1, s - 1)], fill=(214, 200, 178))
        d.line([(0, k + 1), (s - 1, k + 1)], fill=(214, 200, 178))
    return img


def tex_parede():
    s = 128
    arr = flat((s, s), "C8C2B4")
    streak = np.repeat(grain(np.zeros((1, s, 1), np.float32), 5, 3), s, axis=0)
    arr = arr + streak + tileable_blur(grain(np.zeros((s, s, 1), np.float32), 7, 8), 2)
    arr = grain(arr, 3)
    # Mancha de umidade vindo de baixo.
    for y in range(s):
        arr[y] -= max(0.0, (y - s * 0.78)) * 0.55
    return to_image(arr)


def tex_rodape():
    s = 64
    arr = grain(flat((s, s), "6F6B64"), 5, 2)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (s - 1, 0)], fill=(92, 88, 82))
    d.line([(0, s - 1), (s - 1, s - 1)], fill=(52, 50, 46))
    return img


def tex_forro():
    s = 128
    arr = grain(flat((s, s), "B7B2A6"), 4, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    # Placas 0,6 m: perfil T mais escuro nas bordas (tile de 1,2 m = 2x2).
    for k in (0, 64):
        d.line([(k, 0), (k, s - 1)], fill=(120, 116, 108))
        d.line([(0, k), (s - 1, k)], fill=(120, 116, 108))
        d.line([(k + 1, 0), (k + 1, s - 1)], fill=(206, 202, 192))
        d.line([(0, k + 1), (s - 1, k + 1)], fill=(206, 202, 192))
    # Furinhos de forro acústico.
    for _ in range(260):
        x, y = RNG.integers(0, s, 2)
        d.point((int(x), int(y)), fill=(132, 128, 118))
    # Manchas de infiltração.
    for _ in range(3):
        cx, cy = RNG.integers(8, s - 8, 2)
        for r in range(7, 0, -1):
            shade = 150 + r * 4
            d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(shade, shade - 10, shade - 30))
    return img


def tex_madeira():
    s = 64
    arr = flat((s, s), "8C6B3E")
    for row in range(0, s, 16):
        tint = float(RNG.normal(0, 9))
        arr[row : row + 16] += tint
        arr[row] -= 34  # fresta entre tábuas
    fibers = np.repeat(grain(np.zeros((s, 1, 1), np.float32), 8, 2), s, axis=1)
    arr = grain(arr + fibers, 3)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    for _ in range(5):  # nós
        x, y = RNG.integers(4, s - 4, 2)
        d.ellipse([x - 2, y - 1, x + 2, y + 1], outline=(92, 66, 34))
    return img


def tex_papelao(dark=False):
    s = 64
    base = "8D6948" if dark else "B58962"
    arr = flat((s, s), base)
    ridges = np.tile(np.sin(np.arange(s) * 1.1)[None, :, None] * 5, (s, 1, 1))
    arr = grain(arr + ridges, 4, 1)
    return to_image(arr)


def tex_metal():
    s = 64
    arr = flat((s, s), "5C636A")
    arr = arr + np.repeat(grain(np.zeros((s, 1, 1), np.float32), 5, 1), s, axis=1)
    arr = grain(arr, 3)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    for _ in range(8):  # riscos
        x, y = RNG.integers(0, s - 10, 2)
        d.line([(x, y), (x + int(RNG.integers(3, 10)), y + int(RNG.integers(-1, 2)))], fill=(118, 124, 130))
    return img


def tex_gondola():
    s = 64
    arr = grain(flat((s, s), "C4622D"), 4, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    # Chapa pintada: dobra vertical a cada 32 px (0,5 m), riscos e lascas.
    for x in (0, 32):
        d.line([(x, 0), (x, s - 1)], fill=(222, 120, 72))
        d.line([(x + 1, 0), (x + 1, s - 1)], fill=(150, 66, 28))
    for _ in range(10):
        x, y = RNG.integers(0, s - 8, 2)
        d.line([(x, y), (x + int(RNG.integers(2, 8)), y + int(RNG.integers(-1, 2)))], fill=(170, 80, 40))
    for _ in range(6):
        x, y = RNG.integers(0, s, 2)
        d.point((int(x), int(y)), fill=(120, 120, 118))
    return img


def tex_bandeja():
    s = 64
    arr = grain(flat((s, s), "E6DECF"), 4, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    for x in range(0, s, 16):
        d.line([(x, 0), (x, s - 1)], fill=(206, 198, 184))
    return img


def tex_freezer():
    s = 64
    arr = grain(flat((s, s), "E8E6E0"), 3, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (s - 1, 0)], fill=(196, 194, 186))
    d.line([(0, 32), (s - 1, 32)], fill=(214, 212, 204))
    for _ in range(14):
        x, y = RNG.integers(0, s, 2)
        d.point((int(x), int(y)), fill=(168, 166, 156))
    return img


def tex_rack_azul():
    s = 64
    arr = grain(flat((s, s), "2C5E8C"), 3, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    # Furos de encaixe das vigas na coluna (a cada 0,125 m: 8 px por 0,5 m = 16 px/m... 4 por tile).
    for y in range(8, s, 16):
        d.rectangle([28, y, 35, y + 3], fill=(14, 30, 48))
    d.line([(0, 0), (0, s - 1)], fill=(60, 110, 156))
    d.line([(s - 1, 0), (s - 1, s - 1)], fill=(18, 44, 70))
    return img


def tex_rack_laranja():
    s = 64
    arr = grain(flat((s, s), "D9731C"), 3, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (s - 1, 0)], fill=(244, 156, 70))
    d.line([(0, s - 1), (s - 1, s - 1)], fill=(140, 66, 10))
    for x in range(10, s, 32):
        d.line([(x, 6), (x, s - 7)], fill=(198, 98, 12))
    for _ in range(10):  # lascas de tinta
        x, y = RNG.integers(0, s, 2)
        d.point((int(x), int(y)), fill=(110, 110, 112))
    return img


def tex_rack_branco():
    s = 64
    arr = grain(flat((s, s), "E4E2DC"), 2.5, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    # Furos de encaixe da coluna e vinco da chapa branca/cinza claro.
    for y in range(8, s, 16):
        d.rectangle([29, y, 34, y + 3], fill=(166, 164, 158))
    d.line([(0, 0), (0, s - 1)], fill=(244, 242, 238))
    d.line([(s - 1, 0), (s - 1, s - 1)], fill=(196, 194, 188))
    return img


def tex_carrinho():
    s = 64
    arr = grain(flat((s, s), "A9AEB3"), 4, 1)
    img = to_image(arr)
    d = ImageDraw.Draw(img)
    for x in range(0, s, 16):
        d.line([(x, 0), (x, s - 1)], fill=(130, 134, 140))
    for _ in range(12):
        x, y = RNG.integers(0, s, 2)
        d.point((int(x), int(y)), fill=(150, 90, 40))
    return img


# -------------------------------------------------------------------- atlas


def cell_base(color, noise=3):
    return Image.fromarray(np.clip(grain(flat((CELL, CELL), color), noise, 1), 0, 255).astype(np.uint8), "RGB")


def label(draw, box, fill, text, ink, size=8):
    x0, y0, x1, y1 = box
    draw.rectangle(box, fill=fill)
    pixel_text(draw, ((x0 + x1) // 2, (y0 + y1) // 2), text, ink, size, anchor="mm")


def cell_caixa_lado():
    img = cell_base("B58962", 4)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 6], fill=(165, 122, 86))  # aba
    d.line([(0, 7), (CELL - 1, 7)], fill=(120, 86, 56))
    pixel_text(d, (32, 34), "FRÁGIL", (84, 52, 30), 9, "mm")
    d.polygon([(10, 52), (18, 44), (26, 52)], outline=(84, 52, 30))
    d.polygon([(38, 52), (46, 44), (54, 52)], outline=(84, 52, 30))
    return img


def cell_caixa_topo():
    img = cell_base("B58962", 4)
    d = ImageDraw.Draw(img)
    d.rectangle([27, 0, 36, CELL - 1], fill=(214, 198, 150))
    d.line([(27, 0), (27, CELL - 1)], fill=(176, 158, 112))
    d.line([(36, 0), (36, CELL - 1)], fill=(176, 158, 112))
    return img


def cell_caixa_grande():
    img = cell_base("9C7650", 4)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 6], fill=(140, 104, 72))
    label(d, [10, 18, 54, 46], (214, 202, 168), "CX 13", (40, 36, 30), 10)
    d.rectangle([12, 50, 52, 52], fill=(70, 50, 34))
    return img


def cell_saco(body, band, text, ink):
    img = cell_base(body, 3)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 5], fill=band)  # costura de topo
    d.rectangle([0, CELL - 4, CELL - 1, CELL - 1], fill=band)
    label(d, [8, 14, 56, 40], (240, 236, 224), text, ink, 9)
    d.rectangle([8, 44, 56, 50], fill=band)
    pixel_text(d, (32, 57), "5 KG", (250, 248, 240), 7, "mm")
    return img


def cell_latas(body, band, text):
    img = cell_base((232, 236, 238), 2)  # filme
    d = ImageDraw.Draw(img)
    for i in range(4):
        x0 = 2 + i * 15
        d.rectangle([x0, 4, x0 + 12, 60], fill=body)
        d.rectangle([x0, 4, x0 + 12, 9], fill=(190, 194, 198))  # tampa
        d.rectangle([x0, 55, x0 + 12, 60], fill=(190, 194, 198))
        d.rectangle([x0, 26, x0 + 12, 38], fill=band)
        d.line([(x0 + 2, 10), (x0 + 2, 54)], fill=(255, 255, 255))
    pixel_text(d, (32, 32), text, (30, 30, 30), 7, "mm")
    return img


def cell_plastico_agua():
    img = cell_base((190, 214, 232), 3)
    d = ImageDraw.Draw(img)
    for i in range(3):
        x0 = 4 + i * 20
        d.rectangle([x0, 14, x0 + 15, 60], fill=(210, 232, 246))
        d.rectangle([x0 + 4, 6, x0 + 11, 14], fill=(210, 232, 246))
        d.rectangle([x0 + 3, 3, x0 + 12, 6], fill=(40, 100, 170))
        d.rectangle([x0, 28, x0 + 15, 46], fill=(36, 96, 170))
    pixel_text(d, (32, 37), "ÁGUA", (255, 255, 255), 8, "mm")
    return img


def cell_fardo_papel():
    img = cell_base((244, 238, 240), 2)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 14], fill=(226, 120, 150))
    pixel_text(d, (32, 8), "PAPEL", (255, 255, 255), 8, "mm")
    for i in range(4):
        cx = 8 + i * 16
        d.ellipse([cx - 6, 24, cx + 6, 36], outline=(206, 200, 204))
        d.ellipse([cx - 6, 42, cx + 6, 54], outline=(206, 200, 204))
    return img


def cell_garrafao():
    img = cell_base((44, 110, 156), 3)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 18, CELL - 1, 48], fill=(236, 240, 244))
    pixel_text(d, (32, 29), "ÁGUA", (30, 80, 130), 9, "mm")
    pixel_text(d, (32, 41), "20 L", (30, 80, 130), 8, "mm")
    d.line([(0, 50), (CELL - 1, 50)], fill=(30, 80, 120))
    return img


def cell_tampa():
    img = cell_base((234, 232, 226), 3)
    d = ImageDraw.Draw(img)
    for k in range(-CELL, CELL, 16):  # vincos do filme plástico
        d.line([(k, 0), (k + CELL, CELL)], fill=(218, 216, 208))
    return img


def cell_fardo_detergente():
    img = cell_base((226, 214, 82), 3)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 12], fill=(60, 150, 96))
    pixel_text(d, (32, 7), "DETERG.", (255, 255, 255), 7, "mm")
    for i in range(3):
        x0 = 6 + i * 20
        d.rectangle([x0, 22, x0 + 14, 58], fill=(244, 236, 120))
        d.rectangle([x0 + 4, 16, x0 + 10, 22], fill=(60, 150, 96))
        d.rectangle([x0 + 2, 34, x0 + 12, 46], fill=(60, 150, 96))
    return img


def cell_fardo_oleo():
    img = cell_base((236, 190, 60), 3)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 12], fill=(190, 60, 40))
    pixel_text(d, (32, 7), "ÓLEO", (255, 255, 255), 8, "mm")
    for i in range(3):
        x0 = 6 + i * 20
        d.rectangle([x0, 22, x0 + 14, 58], fill=(246, 214, 96))
        d.rectangle([x0 + 5, 16, x0 + 9, 22], fill=(190, 60, 40))
        d.rectangle([x0 + 2, 34, x0 + 12, 44], fill=(190, 60, 40))
    return img


def cell_sombra():
    return cell_base((54, 52, 50), 2)


def cell_caixa_verde():
    img = cell_base((34, 118, 92), 4)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 6], fill=(24, 92, 70))
    d.ellipse([14, 14, 50, 44], fill=(228, 196, 104), outline=(24, 92, 70))
    pixel_text(d, (32, 29), "LIMPO", (24, 92, 70), 8, "mm")
    d.rectangle([10, 50, 54, 55], fill=(228, 196, 104))
    return img


def cell_frasco(body, cap, label_fill, title, ink=(255, 255, 255)):
    img = cell_base(body, 3)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 11], fill=cap)
    d.rectangle([0, 12, CELL - 1, 15], fill=(235, 235, 235))
    d.rectangle([6, 20, CELL - 7, 50], fill=label_fill)
    pixel_text(d, (32, 35), title, ink, 8, "mm")
    d.line([(0, 54), (CELL - 1, 54)], fill=cap)
    return img


def cell_pet_refri():
    img = cell_base((44, 106, 56), 3)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 10], fill=(210, 38, 34))
    d.rectangle([0, 20, CELL - 1, 46], fill=(208, 36, 32))
    pixel_text(d, (32, 33), "REFRI", (255, 255, 255), 9, "mm")
    return img


def cell_caixa_leite():
    img = cell_base((238, 238, 234), 2)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 12], fill=(42, 92, 168))
    d.rectangle([8, 22, CELL - 9, 44], fill=(42, 92, 168))
    pixel_text(d, (32, 33), "LEITE", (255, 255, 255), 8, "mm")
    d.rectangle([0, 54, CELL - 1, CELL - 1], fill=(196, 54, 46))
    return img


def cell_pote_creme():
    img = cell_base((242, 234, 212), 2)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, CELL - 1, 14], fill=(214, 152, 42))
    d.rectangle([6, 22, CELL - 7, 48], fill=(182, 54, 72))
    pixel_text(d, (32, 35), "CREME", (255, 255, 255), 8, "mm")
    return img


def cell_pacote_biscoito():
    img = cell_base((224, 68, 48), 3)
    d = ImageDraw.Draw(img)
    d.rectangle([6, 14, CELL - 7, 48], fill=(248, 224, 140))
    pixel_text(d, (32, 31), "CHOC", (94, 46, 24), 9, "mm")
    return img


def cell_etiqueta_amarela():
    img = cell_base((244, 206, 24), 2)
    d = ImageDraw.Draw(img)
    d.rectangle([2, 2, CELL - 3, 14], fill=(210, 38, 30))
    pixel_text(d, (32, 38), "R$ 9,99", (24, 24, 24), 9, "mm")
    return img


def build_atlas():
    makers = {
        "caixa_lado": cell_caixa_lado,
        "caixa_topo": cell_caixa_topo,
        "caixa_grande": cell_caixa_grande,
        "caixa_verde": cell_caixa_verde,
        "saco_arroz": lambda: cell_saco((210, 214, 200), (58, 120, 66), "ARROZ", (40, 90, 50)),
        "saco_feijao": lambda: cell_saco((150, 104, 66), (110, 62, 34), "FEIJÃO", (90, 50, 28)),
        "saco_acucar": lambda: cell_saco((214, 226, 240), (52, 96, 170), "AÇÚCAR", (40, 76, 140)),
        "saco_farinha": lambda: cell_saco((236, 218, 168), (200, 120, 40), "FARINHA", (150, 84, 24)),
        "latas_cola": lambda: cell_latas((176, 40, 36), (240, 240, 240), "COLA"),
        "latas_limao": lambda: cell_latas((82, 164, 72), (250, 240, 120), "LIMÃO"),
        "plastico_agua": cell_plastico_agua,
        "fardo_papel": cell_fardo_papel,
        "garrafao": cell_garrafao,
        "tampa_branca": cell_tampa,
        "fardo_detergente": cell_fardo_detergente,
        "fardo_oleo": cell_fardo_oleo,
        "frasco_azul": lambda: cell_frasco((36, 104, 186), (240, 240, 240), (240, 244, 250), "LIMP", (24, 68, 134)),
        "frasco_rosa": lambda: cell_frasco((212, 54, 128), (246, 232, 238), (252, 242, 246), "AMAC", (164, 34, 96)),
        "frasco_verde": lambda: cell_frasco((48, 164, 76), (235, 240, 235), (240, 250, 240), "PINHO", (28, 112, 48)),
        "frasco_amarelo": lambda: cell_frasco((236, 194, 48), (204, 52, 36), (252, 246, 218), "CLORO", (148, 42, 26)),
        "frasco_vermelho": lambda: cell_frasco((198, 42, 42), (240, 240, 240), (250, 238, 238), "MULT", (146, 26, 26)),
        "frasco_branco": lambda: cell_frasco((236, 236, 232), (48, 112, 180), (48, 112, 180), "ALVEJ", (255, 255, 255)),
        "pet_refri": cell_pet_refri,
        "caixa_leite": cell_caixa_leite,
        "pote_creme": cell_pote_creme,
        "pacote_biscoito": cell_pacote_biscoito,
        "etiqueta_amarela": cell_etiqueta_amarela,
        "sombra": cell_sombra,
    }
    atlas = Image.new("RGB", (ATLAS_W, ATLAS_H), (255, 0, 255))
    for index, name in enumerate(CELLS):
        cell = makers[name]()
        atlas.paste(cell, ((index % COLUMNS) * CELL, (index // COLUMNS) * CELL))
    return atlas


def main():
    save("concreto.png", tex_concreto())
    save("parede.png", tex_parede())
    save("rodape.png", tex_rodape())
    save("forro.png", tex_forro())
    save("madeira.png", tex_madeira())
    save("papelao.png", tex_papelao())
    save("papelao_tampa.png", tex_papelao(True))
    save("metal.png", tex_metal())
    save("gondola.png", tex_gondola())
    save("bandeja.png", tex_bandeja())
    save("freezer.png", tex_freezer())
    save("rack_azul.png", tex_rack_azul())
    save("rack_laranja.png", tex_rack_laranja())
    save("rack_branco.png", tex_rack_branco())
    save("carrinho.png", tex_carrinho())
    save("produtos.png", build_atlas())
    missing = [f for f, _t in TEXTURES.values() if not os.path.exists(os.path.join(OUT, f))]
    if missing:
        raise SystemExit("texturas sem arquivo: %s" % missing)


if __name__ == "__main__":
    main()
