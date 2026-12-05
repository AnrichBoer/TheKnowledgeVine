#!/usr/bin/env python3
"""Build the two-page staff guide using real portal UI and fictional training data.

Screenshot sources are browser captures at phone width, not native phone captures.
This guide is separate from the parent's draft phone-installation document.
Run using the bundled Python runtime with reportlab and Pillow available.
"""
from pathlib import Path
import json

from PIL import Image
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen import canvas
from reportlab.platypus import Paragraph

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'output/pdf/knowledge-vine-teacher-daily-notes-guide.pdf'
IMAGES = ROOT / 'docs/portal-designs/staff-training'
LOGO = ROOT / 'knowledevinefront/design/brand/knowledge-vine-horizontal.png'
PORTAL = 'https://www.knowledgevinemontessori.co.za/portal/login'
GREEN = colors.HexColor('#184f36')
GOLD = colors.HexColor('#a38748')
CREAM = colors.HexColor('#fcfaf4')
PALE = colors.HexColor('#eaf0e4')
INK = colors.HexColor('#294637')
MUTED = colors.HexColor('#617066')
BORDER = colors.HexColor('#d5ddcf')
WIDTH, HEIGHT = A4
MARGIN = 38
CONTENT = WIDTH - 2 * MARGIN
LEFT_WIDTH = 279
SHOT_X, SHOT_WIDTH = 359, 198


def fonts():
    base = Path('/usr/share/fonts/truetype')
    for name, file in [('Body', 'dejavu/DejaVuSans.ttf'),
                       ('BodyBold', 'dejavu/DejaVuSans-Bold.ttf'),
                       ('Display', 'liberation/LiberationSerif-Regular.ttf')]:
        pdfmetrics.registerFont(TTFont(name, str(base / file)))
    pdfmetrics.registerFontFamily('Body', normal='Body', bold='BodyBold')


def text(c, value, x, top, width, size=10, leading=14.8, colour=INK,
         bold=False, max_height=None):
    p = Paragraph(value, ParagraphStyle('guide', fontName='BodyBold' if bold else 'Body',
                  fontSize=size, leading=leading, textColor=colour))
    _, h = p.wrap(width, HEIGHT)
    if max_height is not None:
        assert h <= max_height + .01, f'Text overflow ({h} > {max_height}): {value}'
    p.drawOn(c, x, HEIGHT - top - h)
    return top + h


def card(c, x, top, width, height, fill=PALE, border=False):
    c.setFillColor(fill)
    c.setStrokeColor(BORDER)
    c.setLineWidth(.6)
    c.roundRect(x, HEIGHT - top - height, width, height, 9,
                stroke=1 if border else 0, fill=1)


def step(c, number, title, body, top, max_height=83):
    c.setFillColor(GREEN)
    c.circle(MARGIN + 11, HEIGHT - top - 10, 11, stroke=0, fill=1)
    c.setFillColor(colors.white)
    c.setFont('BodyBold', 10)
    c.drawCentredString(MARGIN + 11, HEIGHT - top - 13.4, str(number))
    text(c, title, MARGIN + 32, top, LEFT_WIDTH - 32, size=11.2,
         leading=16, colour=GREEN, bold=True, max_height=32)
    return text(c, body, MARGIN + 32, top + 25, LEFT_WIDTH - 32,
                size=10, leading=14.8, max_height=max_height)


def screenshot(c, filename, region, x, top, width):
    """Clip the original capture inside the PDF; never alter the screenshot text."""
    path = IMAGES / filename
    with Image.open(path) as im:
        source_w, source_h = im.size
    scale = width / region['width']
    h = region['height'] * scale
    card(c, x - 1, top - 1, width + 2, h + 2, colors.white, border=True)
    c.saveState()
    clip = c.beginPath()
    clip.rect(x, HEIGHT - top - h, width, h)
    c.clipPath(clip, stroke=0)
    c.drawImage(str(path), x - region['x'] * scale,
                HEIGHT - top - (source_h - region['y']) * scale,
                source_w * scale, source_h * scale, mask='auto')
    c.restoreState()
    return top + h


def header(c, page, title, subtitle):
    c.setFillColor(CREAM)
    c.rect(0, 0, WIDTH, HEIGHT, stroke=0, fill=1)
    c.setFillColor(colors.white)
    c.rect(0, HEIGHT - 93, WIDTH, 93, stroke=0, fill=1)
    c.drawImage(str(LOGO), MARGIN, HEIGHT - 80, 173, 63,
                preserveAspectRatio=True, mask='auto')
    c.setFillColor(GOLD)
    c.setFont('BodyBold', 8.3)
    c.drawRightString(WIDTH - MARGIN, HEIGHT - 41, 'TEACHER QUICK GUIDE')
    c.setFillColor(MUTED)
    c.setFont('Body', 9)
    c.drawRightString(WIDTH - MARGIN, HEIGHT - 57, 'Daily student updates')
    c.setStrokeColor(GOLD)
    c.setLineWidth(.6)
    c.line(MARGIN, HEIGHT - 97, WIDTH - MARGIN, HEIGHT - 97)
    c.setFillColor(GREEN)
    c.setFont('Display', 30)
    c.drawString(MARGIN, HEIGHT - 135, title)
    text(c, subtitle, MARGIN, 149, CONTENT, size=10.4, leading=15, colour=MUTED)
    c.setStrokeColor(BORDER)
    c.line(MARGIN, 31, WIDTH - MARGIN, 31)
    text(c, 'School office: <link href="mailto:info@knowledgevinemontessori.co.za" '
         'color="#184f36">info@knowledgevinemontessori.co.za</link>',
         MARGIN, HEIGHT - 22, CONTENT - 105, size=7.1, leading=10, colour=MUTED)
    c.setFont('Body', 7.1)
    c.setFillColor(MUTED)
    c.drawRightString(WIDTH - MARGIN, 13, f'16 October 2026   |   {page} / 2')


def page_one(c, regions):
    header(c, 1, 'Daily notes, made simple.', 'A simple routine for keeping families connected.')
    card(c, MARGIN, 178, CONTENT, 94)
    text(c, 'OPEN YOUR PORTAL', MARGIN + 13, 188, CONTENT - 26,
         size=8.5, leading=12, colour=GREEN, bold=True)
    text(c, 'Tap the <b>Knowledge Vine Portal</b> icon, or open:<br/>'
         f'<link href="{PORTAL}" color="#184f36"><b>www.knowledgevinemontessori.co.za/portal/login</b></link>',
         MARGIN + 13, 205, CONTENT - 26, size=9, leading=13, max_height=26)
    text(c, '<b>First time?</b> Use the school welcome email to set your password, then sign in. '
         'Setup links expire after 24 hours; ask the school office for a new link if needed.',
         MARGIN + 13, 236, CONTENT - 26, size=8.8, leading=12, max_height=26)

    step(c, 1, 'Sign in', 'Use your own teacher email address and password. '
         'You will open <b>Daily updates</b> and see <b>Your students</b>.', 294, max_height=74)
    step(c, 2, 'Check the school date', "Today is selected automatically. Check <b>School date</b>; "
         "choose an earlier day only when needed. Dates use South African time. "
         "Parents can see only the current year's shared notes.", 420, max_height=89)
    step(c, 3, 'Choose the child', 'Find the name, then tap <b>Write a note</b>. '
         'If a draft already exists, tap <b>Continue draft</b>. '
         'Use <b>Find a student</b> to search.', 550, max_height=75)
    text(c, '<b>Missing a student?</b><br/>Only children assigned to your teacher account appear. '
         'Ask the school office to check the link.',
         MARGIN + 32, 666, LEFT_WIDTH - 32, size=9.1, leading=13, max_height=52)

    region = dict(regions['worklist'])
    region['y'] += 20
    region['height'] -= 112
    bottom = screenshot(c, 'worklist.jpg', region, SHOT_X, 290, SHOT_WIDTH)
    assert bottom < 716
    text(c, 'Example screen at phone width.<br/>Fictional names; your list will differ.',
         SHOT_X, bottom + 10, SHOT_WIDTH, size=7.5, leading=10.5, colour=MUTED, max_height=22)

    card(c, MARGIN, 744, CONTENT, 53, colors.white, border=True)
    w = CONTENT / 3
    for i, (title, body, colour) in enumerate([
            ('Not started', 'No note saved for this date.', MUTED),
            ('Draft', 'Saved. Parents cannot see it.', GOLD),
            ('Shared', 'Visible to linked parents.', GREEN)]):
        x = MARGIN + i * w + 12
        text(c, title, x, 754, w - 24, size=9.4, leading=13, colour=colour, bold=True)
        text(c, body, x, 771, w - 24, size=8.1, leading=10.5, max_height=21)
    c.showPage()


def page_two(c, regions):
    header(c, 2, 'Write. Save. Share.', 'One written update per child, per school date.')
    card(c, MARGIN, 178, CONTENT, 39)
    text(c, '<b>Notes do not save automatically.</b> Save a draft as you go.',
         MARGIN + 13, 190, CONTENT - 26, size=10, leading=14, max_height=15)

    step(c, 4, 'Write about their day', 'In <b>How was their day?</b>, describe a learning activity, '
         'a social moment or a proud achievement. Aim for about <b>three short paragraphs</b>, '
         'within <b>2,000 characters</b>. Write only about this child.', 241, max_height=89)
    step(c, 5, 'Save your draft', 'Tap <b>Save draft</b>. Wait for <b>All changes saved</b> '
         'or the draft-saved message. Parents cannot see this draft.', 368, max_height=74)
    step(c, 6, 'Share when ready', "Check the child's name, date and wording. Tap <b>Share with parents</b>, "
         'then <b>Confirm sharing</b>. Look for <b>Shared</b> or <b>Note shared with parents</b>.',
         471, max_height=89)
    text(c, 'Parents read the note in their portal. Sharing does not send an email or push notification.',
         MARGIN + 32, 586, LEFT_WIDTH - 32, size=9.1, leading=13, max_height=52)

    bottom = screenshot(c, 'note-editor.jpg', regions['editor'], SHOT_X, 239, SHOT_WIDTH)
    assert bottom < 641
    text(c, 'Example draft with unsaved changes.<br/>Save it before leaving the note.',
         SHOT_X, bottom + 9, SHOT_WIDTH, size=7.5, leading=10.5, colour=MUTED, max_height=22)

    card(c, MARGIN, 672, CONTENT, 59, colors.white, border=True)
    text(c, 'Need to correct a shared note?', MARGIN + 13, 682, CONTENT - 26,
         size=10.7, leading=15, colour=GREEN, bold=True)
    text(c, 'Go <b>Back to your students</b>, choose <b>View / correct note</b>, '
         'edit the text and tap <b>Save correction</b>. The note stays visible to parents.',
         MARGIN + 13, 701, CONTENT - 26, size=9.1, leading=12.5, max_height=25)

    col = (CONTENT - 25) / 2
    text(c, 'If saving fails', MARGIN, 746, col, size=9.4, leading=13, colour=GREEN, bold=True)
    text(c, 'Stay on the note, reconnect and retry. Do not close or refresh unsaved text. '
         'Wait for <b>All changes saved</b>.', MARGIN, 764, col,
         size=8.6, leading=12, max_height=37)
    text(c, 'Keep school devices private', MARGIN + col + 25, 746, col,
         size=9.4, leading=13, colour=GREEN, bold=True)
    text(c, 'After 30 minutes of inactivity, sign in again with the same account. '
         'Save, then <b>Sign out</b> on shared devices.', MARGIN + col + 25, 764, col,
         size=8.6, leading=12, max_height=37)
    c.showPage()


def main():
    fonts()
    regions = json.loads((IMAGES / 'capture-regions.json').read_text())
    OUT.parent.mkdir(parents=True, exist_ok=True)
    c = canvas.Canvas(str(OUT), pagesize=A4, pageCompression=1)
    c.setTitle('Knowledge Vine - Teacher daily notes quick guide')
    c.setAuthor('Knowledge Vine Montessori')
    c.setSubject('Two-page staff training: sign in, choose a child, draft, share and correct daily notes')
    page_one(c, regions)
    page_two(c, regions)
    c.save()
    print(OUT)


if __name__ == '__main__':
    main()
