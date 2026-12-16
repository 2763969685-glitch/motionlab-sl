"""Shared paint specifications. The in-game primitives use the solid swatches."""
from pathlib import Path

ROOT=Path(__file__).resolve().parent
KEYS='porcelain limb metal base rubber accent shade light pin ink glass deep sky'.split()
SCHEMES={
 'blue':('霜蓝','F3F7FF DAE5F0 8296B4 233249 111F33 2865DE 163C93 6BDEFF FFB849 122C54 127FC3 061737 39EDFF'),
 'amber':('日落','FFF2DA E5DDCF A49889 38373A 252631 EA5227 943224 FFC575 60E7EB 472D2B F78521 3B151E FFE17B'),
 'night':('夜巡','44546D 303C54 7C93B2 192338 101825 13B8A9 176076 A2FFE4 FF824B E2F4FF 15D5BC 042240 84FFE9')
}
def palette(key):
    return dict(zip(KEYS,SCHEMES[key][1].split(),strict=True),frost={
        'blue':'E0F3FF','amber':'FFE7C9','night':'ADE8EE'}[key],lens={
        'blue':'0C518A','amber':'CA651E','night':'0A9D9D'}[key])

def table():
    values=[palette(k) for k in SCHEMES]
    return {values[0][r]:[p[r] for p in values] for r in values[0]}

def menu():
    # Use identical labels and chips in the turntable and the rig viewer.
    options=[]
    for i,(code,(label,_)) in enumerate(SCHEMES.items()):
        c=palette(code)
        options.append(f'<button type="button" data-coat="{i}" title="{label}" aria-label="{label}" aria-pressed="{str(i==0).lower()}" style="--c1:#{c["porcelain"]};--c2:#{c["accent"]};--c3:#{c["rubber"]}"><i></i><span>{label}</span></button>')
    return '<div class="paints" role="group" aria-label="涂装">'+''.join(options)+'</div>'

def controls(template):
    return template.replace('@@COATS@@',menu()).replace('@@COATCSS@@',(ROOT/'coats.css').read_text('utf8'))

def viewer_template(*,pale=False):
    """Both models use the same comparison controls and the same view transforms."""
    labels = {
        'TITLE': '苍白之马 · SL 15.0' if pale else 'SL 15.0 · 分段同步 1.22',
        'A_LABEL': '折面款' if pale else '原同步',
        'B_LABEL': '圆盔款' if pale else '优化后',
        'A_TITLE': '1.18 折面盔与 V 形胸甲' if pale else '1.21 原同步',
        'B_TITLE': '苍白之马 · 圆盔与短背心' if pale else '1.22 分段同步',
        'BASELINE': '折面' if pale else '1.21 ',
        'CURRENT': '圆盔' if pale else '1.22 ',
        'INSPECT': '头盔' if pale else '胸甲',
        'CHEST_TAB': '' if pale else '<button data-view="shell">胸甲</button>',
        'EXTRA_VIEW': '<button data-view="shell">胸甲</button>' if pale else '<button data-view="knees">护膝</button>',
        'PALE': 'true' if pale else 'false',
        'LIGHTING': (ROOT/'lighting.js').read_text('utf8'),
    }
    page=controls((ROOT/'fit.html').read_text('utf8'))
    for tag,value in labels.items():
        field='@@'+tag+'@@'
        assert field in page
        page=page.replace(field,value)
    return page
