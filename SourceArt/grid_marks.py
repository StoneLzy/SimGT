"""Draw the five SimGT grid glyphs, without depending on a system typeface.

Run with .work/py SourceArt/grid_marks.py after editing the master outlines.
Caps are 760 units tall, positive Y points down in the drafting space.
"""
from pathlib import Path
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.transformPen import TransformPen
from fontTools.svgLib.path import parse_path

# Open terminals and a half-round shoulder keep both counters of 3 visible
# under perspective lighting. All figures share their advance; 1 is centred
# on the mass of its stem instead of the left edge of the flag.
marks = {
    "three": (51, 782, """
      M 21 204 C 34 74 147 -10 313 -10
      C 474 -10 577 65 577 188 C 577 284 529 341 440 365
      C 540 380 600 444 600 541 C 600 681 483 771 297 771
      C 115 771 6 681 0 543 L 156 543
      C 165 609 220 647 301 647 C 388 647 439 604 439 537
      C 439 469 386 432 283 432 L 211 432 L 235 312 L 285 312
      C 374 312 423 271 423 211 C 423 151 380 113 305 113
      C 231 113 186 148 174 204 Z """),
    "two": (56, 782, """
      M 17 244 C 20 88 136 -10 308 -10 C 485 -10 583 84 583 216
      C 583 329 512 395 421 465 L 210 628 L 589 628 L 561 760
      L 0 760 L 0 650 L 299 396 C 394 315 423 285 423 221
      C 423 159 382 116 305 116 C 227 116 179 163 174 244 Z """),
    "one": (124, 782, """
      M 0 143 L 207 0 L 349 0 L 349 760 L 186 760
      L 186 165 L 0 286 Z """),
    "G": (16, 792, """
      M 678 234 C 659 88 539 -10 349 -10 C 136 -10 1 133 1 382
      C 1 633 133 771 354 771 C 566 771 690 635 690 431 L 690 332
      L 368 332 L 344 452 L 534 452 C 534 559 462 638 353 638
      C 230 638 161 552 161 382 C 161 218 231 124 350 124
      C 433 124 494 165 514 234 Z """),
    "O": (17, 825, """
      M 354 -10 C 134 -10 0 135 0 381 C 0 628 134 771 354 771
      C 575 771 709 628 709 381 C 709 135 575 -10 354 -10 Z
      M 354 125 C 477 125 548 217 548 381 C 548 545 477 637 354 637
      C 231 637 161 545 161 381 C 161 217 231 125 354 125 Z """),
}


def generate(path):
    fb = FontBuilder(1000, isTTF=True)
    fb.setupGlyphOrder([".notdef", "space", *marks])
    fb.setupCharacterMap({32:"space", **dict(zip(map(ord, "321GO"),marks))})
    glyphs = {k: TTGlyphPen(None).glyph() for k in (".notdef", "space")}
    metrics = {k: (310, 0) for k in glyphs}
    for name, (start, advance, outline) in marks.items():
        pen = TTGlyphPen(None)
        quadratic = Cu2QuPen(pen, max_err=.55, reverse_direction=name in ("G","O"))
        tilted = TransformPen(quadratic, (1.,0.,-.181,-1., start+137.56,760.))
        parse_path(outline, tilted)
        glyph = pen.glyph()
        glyph.recalcBounds(None)
        glyphs[name] = glyph
        metrics[name] = (advance,glyph.xMin)
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics(metrics)
    fb.setupHorizontalHeader(ascent=880,descent=-120,lineGap=0)
    fb.setupOS2(sTypoAscender=880,sTypoDescender=-120,sTypoLineGap=0,usWinAscent=880,
                usWinDescent=120,sCapHeight=760,sxHeight=760)
    name = "SimGTGrid"
    fb.setupNameTable({"familyName":name,"styleName":"Regular","uniqueFontIdentifier":name+" 1.0",
                       "fullName":name,"psName":name,"version":"Version 1.0"})
    fb.setupPost(italicAngle=-10.26)
    fb.setupMaxp()
    fb.font["head"].created = fb.font["head"].modified = 3900000000
    fb.font.recalcTimestamp = False
    fb.save(path)


if __name__ == "__main__":
    generate(Path(__file__).resolve().parents[1]/"Assets/Resources/Style/SimGTGrid.ttf")
