# Layout do atlas de produtos, compartilhado por gerar_texturas.py (desenha)
# e gerar_atacarejo.py (mapeia UVs). Atlas 512x256, 8x4 células de 64 px.
# Linha 0 é o topo da imagem. UV da Unity/Blender tem v = 0 embaixo.

ATLAS_W = 512
ATLAS_H = 256
CELL = 64
COLUMNS = 8

CELLS = (
    # Linha 0: caixas e sacos
    "caixa_lado", "caixa_topo", "caixa_grande", "caixa_verde",
    "saco_arroz", "saco_feijao", "saco_acucar", "saco_farinha",
    # Linha 1: fardos, latas e água
    "latas_cola", "latas_limao", "plastico_agua", "fardo_papel",
    "garrafao", "tampa_branca", "fardo_detergente", "fardo_oleo",
    # Linha 2: fileiras de gôndola inferior (limpeza/higiene/bebidas)
    "frasco_azul", "frasco_rosa", "frasco_verde", "frasco_amarelo",
    "frasco_vermelho", "frasco_branco", "pet_refri", "caixa_leite",
    # Linha 3: extras e acabamentos
    "pote_creme", "pacote_biscoito", "etiqueta_amarela", "sombra",
)


def cell_rect(name, pad=0.75):
    """(u0, v0, u1, v1) da célula, com `pad` px de folga contra sangria."""
    index = CELLS.index(name)
    col = index % COLUMNS
    row = index // COLUMNS
    u0 = (col * CELL + pad) / ATLAS_W
    u1 = ((col + 1) * CELL - pad) / ATLAS_W
    v1 = 1.0 - (row * CELL + pad) / ATLAS_H
    v0 = 1.0 - ((row + 1) * CELL - pad) / ATLAS_H
    return (u0, v0, u1, v1)


# Materiais com textura: nome -> (arquivo, metros por repetição).
# Os modelos mapeiam UV em metros / tile, então o material na Unity fica com
# Tiling 1x1. "Produtos" é o atlas (ver CELLS), sem tile.
TEXTURES = {
    "Concreto": ("concreto.png", 2.0),
    "Forro": ("forro.png", 1.2),
    "Parede": ("parede.png", 2.0),
    "Rodape": ("rodape.png", 1.0),
    "Madeira": ("madeira.png", 1.0),
    "Papelao": ("papelao.png", 1.0),
    "PapelaoTampa": ("papelao_tampa.png", 1.0),
    "Metal": ("metal.png", 1.0),
    "Gondola": ("gondola.png", 1.0),
    "Bandeja": ("bandeja.png", 1.0),
    "Freezer": ("freezer.png", 1.0),
    "RackBranco": ("rack_branco.png", 0.5),
    "RackAzul": ("rack_azul.png", 0.5),
    "RackLaranja": ("rack_laranja.png", 0.5),
    "Carrinho": ("carrinho.png", 0.5),
    "Produtos": ("produtos.png", None),
}

# Smoothness na Unity (URP/Lit). Piso de mármore/granilite polido reflete luzes
# com custo mínimo usando apenas especular GGX padrão.
SMOOTHNESS = {
    "Concreto": 0.82,
    "Freezer": 0.45,
    "Metal": 0.40,
    "RackBranco": 0.35,
    "RackAzul": 0.30,
    "RackLaranja": 0.30,
    "Gondola": 0.30,
    "Bandeja": 0.30,
    "Carrinho": 0.45,
    "Vidro": 0.85,
}
