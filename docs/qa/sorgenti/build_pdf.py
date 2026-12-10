import sys
from datetime import date
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib import colors
from reportlab.lib.units import mm
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.enums import TA_LEFT, TA_CENTER
from reportlab.platypus import (BaseDocTemplate, PageTemplate, Frame, Paragraph, Spacer, Table, TableStyle, CondPageBreak,
                                PageBreak, KeepTogether, NextPageTemplate)
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont

sys.path.insert(0, sys.argv[1])
from qa_cases import SECTIONS, USERS  # noqa: E402

OUT = sys.argv[2]
FD = "/usr/share/fonts/truetype/dejavu/"
pdfmetrics.registerFont(TTFont("Sans", FD + "DejaVuSans.ttf"))
pdfmetrics.registerFont(TTFont("Sans-Bold", FD + "DejaVuSans-Bold.ttf"))

pdfmetrics.registerFontFamily("Sans", normal="Sans", bold="Sans-Bold", italic="Sans", boldItalic="Sans-Bold")

NIGHT = colors.HexColor("#0B1424")
GOLD = colors.HexColor("#F5B82E")
GOLD_DARK = colors.HexColor("#8A5A00")
INK = colors.HexColor("#14213D")
MUTED = colors.HexColor("#4A5568")
LINE = colors.HexColor("#D9DEE7")
BAND = colors.HexColor("#F3F5F9")
SUB = colors.HexColor("#FFF4D6")

PAGE = landscape(A4)
W, H = PAGE
M = 14 * mm

st = {
    "title": ParagraphStyle("t", fontName="Sans-Bold", fontSize=30, leading=36, textColor=colors.white),
    "subtitle": ParagraphStyle("s", fontName="Sans", fontSize=14, leading=20, textColor=colors.HexColor("#BFCBDD")),
    "h1": ParagraphStyle("h1", fontName="Sans-Bold", fontSize=18, leading=23, textColor=INK, spaceAfter=4),
    "h2": ParagraphStyle("h2", fontName="Sans-Bold", fontSize=12, leading=16, textColor=INK, spaceBefore=6, spaceAfter=4),
    "body": ParagraphStyle("b", fontName="Sans", fontSize=9.5, leading=13.5, textColor=INK),
    "muted": ParagraphStyle("m", fontName="Sans", fontSize=9, leading=12.5, textColor=MUTED),
    "cell": ParagraphStyle("c", fontName="Sans", fontSize=8.2, leading=10.8, textColor=INK),
    "cellb": ParagraphStyle("cb", fontName="Sans-Bold", fontSize=8.2, leading=10.8, textColor=INK),
    "id": ParagraphStyle("id", fontName="Sans-Bold", fontSize=8.2, leading=10.8, textColor=GOLD_DARK),
    "th": ParagraphStyle("th", fontName="Sans-Bold", fontSize=8.2, leading=10.5, textColor=colors.white),
    "group": ParagraphStyle("g", fontName="Sans-Bold", fontSize=8.8, leading=11.5, textColor=INK),
    "out": ParagraphStyle("o", fontName="Sans", fontSize=7.6, leading=11, textColor=MUTED),
}

def esc(t):
    return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")

def footer(c, doc):
    c.saveState()
    c.setFont("Sans", 7.5)
    c.setFillColor(MUTED)
    c.drawString(M, 8 * mm, "CardExchange · Piano di test QA · uso interno")
    c.drawRightString(W - M, 8 * mm, f"Pagina {doc.page}")
    c.setStrokeColor(LINE)
    c.line(M, 11 * mm, W - M, 11 * mm)
    c.restoreState()

def cover_bg(c, doc):
    c.saveState()
    c.setFillColor(NIGHT)
    c.rect(0, 0, W, H, stroke=0, fill=1)
    c.setFillColor(GOLD)
    c.rect(M, H - 52 * mm, 40 * mm, 3, stroke=0, fill=1)
    c.restoreState()

doc = BaseDocTemplate(OUT, pagesize=PAGE, leftMargin=M, rightMargin=M, topMargin=M, bottomMargin=16 * mm,
                      title="CardExchange - Piano di test QA", author="CardExchange", subject="Casi di test per tipo di utente")
frame = Frame(M, 16 * mm, W - 2 * M, H - M - 16 * mm, id="f")
cover_frame = Frame(M, M, W - 2 * M, H - 2 * M - 60 * mm, id="cf")
doc.addPageTemplates([PageTemplate(id="cover", frames=[cover_frame], onPage=cover_bg),
                      PageTemplate(id="body", frames=[frame], onPage=footer)])

total = sum(1 for s in SECTIONS for c in s["cases"] if c[1] is not None)
manual_sections = [s for s in SECTIONS if s["code"] != "JOB"]
manual = sum(1 for s in manual_sections for c in s["cases"] if c[1] is not None)
technical = total - manual
TAGS = {"new": ("NUOVO", "#1E7B34"), "upd": ("AGGIORNATO", "#8A5A00")}
def tag(c):
    return c[5] if len(c) > 5 else None
changed = [(s, c) for s in SECTIONS for c in s["cases"] if c[1] is not None and tag(c)]
story = []

# ---------------- Copertina
story += [Paragraph("CardExchange", st["title"]),
          Paragraph("Piano di test QA per tipo di account", ParagraphStyle("x", parent=st["title"], fontSize=22, leading=28, textColor=GOLD)),
          Spacer(1, 10),
          Paragraph(f"{manual} test manuali divisi per account · {technical} test tecnici in appendice · {len(changed)} casi nuovi o aggiornati · versione del {date.today().strftime('%d/%m/%Y')}", st["subtitle"]),
          Spacer(1, 18)]
crow = ParagraphStyle("cr", parent=st["subtitle"], fontSize=11.5, leading=15)
rows = [[Paragraph(f"<b>{s['code']}</b>", ParagraphStyle("cv", parent=crow, textColor=GOLD)),
         Paragraph(esc(s["title"]), crow),
         Paragraph(f"{sum(1 for c in s['cases'] if c[1] is not None)} casi", crow)] for s in SECTIONS]
t = Table(rows, colWidths=[22 * mm, 150 * mm, 30 * mm], hAlign="LEFT")
t.setStyle(TableStyle([("VALIGN", (0, 0), (-1, -1), "TOP"), ("BOTTOMPADDING", (0, 0), (-1, -1), 3), ("TOPPADDING", (0, 0), (-1, -1), 2),
                       ("LINEBELOW", (0, 0), (-1, -2), 0.3, colors.HexColor("#24365A"))]))
story += [t, NextPageTemplate("body"), PageBreak()]

# ---------------- Istruzioni
story.append(Paragraph("Come usare questo documento", st["h1"]))
for p in [
    "I test manuali sono divisi per tipo di account. La prima sezione (<b>GEN</b>) raccoglie le funzionalità comuni a tutti i profili: va eseguita per prima. Le sezioni successive (Collezionista, Venditore, Negozio, Organizzatore, Moderatore e Amministratore) coprono ciò che è specifico di ogni account, con gli utenti di prova da usare; ogni profilo superiore ha anche tutte le funzioni del Collezionista. I test tecnici sui lavori automatici (<b>JOB</b>) sono in appendice: non si fanno dall'app e richiedono lo sviluppo.",
    "I casi introdotti o cambiati con gli ultimi sviluppi hanno l'etichetta <font color='#1E7B34'><b>NUOVO</b></font> o <font color='#8A5A00'><b>AGGIORNATO</b></font> sotto l'ID; l'elenco completo è nella pagina \"Novità di questa versione\". In un ciclo di regressione breve vanno eseguiti almeno questi.",
    "Per ogni caso: eseguire i <b>passi</b>, confrontare con il <b>risultato atteso</b> e segnare l'esito nella colonna a destra (<b>OK</b>, <b>KO</b> o <b>N/A</b> se non applicabile), con il riferimento al bug per i KO.",
    "Ambiente: build di test con il seed degli utenti di prova attivo (ambiente Development). Gli utenti vengono creati all'avvio del backend; il catalogo carte si scarica da solo al primo avvio (JOB-05) e poi ogni notte; per ripopolarlo subito: POST /api/dev/catalog-sync (JOB-06) o, da amministratore, ADM-06. Prima di iniziare verificare con GET /api/dev/catalog-sync che ogni gioco abbia carte: senza catalogo la ricerca dipende dalle fonti esterne.",
    "Ripetere i casi principali su telefono (iPhone e Android, browser e app installata) e su desktop (Chrome, Safari, Firefox). L'app è in italiano e in inglese: almeno un giro completo in inglese.",
]:
    story += [Paragraph(p, st["body"]), Spacer(1, 3)]

story.append(Paragraph("Utenti di prova", st["h2"]))
story.append(Paragraph("Password per tutti: <b>Test1234!</b> · Accesso con nome utente o email (nome utente senza punto, es. testcollezionista@test.cardexchange.local).", st["muted"]))
story.append(Spacer(1, 4))
urows = [[Paragraph("Nome utente", st["th"]), Paragraph("Profilo", st["th"]), Paragraph("Serve per", st["th"])]]
urows += [[Paragraph(f"<b>{u}</b>", st["cell"]), Paragraph(esc(p), st["cell"]), Paragraph(esc(n), st["cell"])] for u, p, n in USERS]
ut = Table(urows, colWidths=[45 * mm, 70 * mm, W - 2 * M - 115 * mm], repeatRows=1)
ut.setStyle(TableStyle([("BACKGROUND", (0, 0), (-1, 0), NIGHT), ("VALIGN", (0, 0), (-1, -1), "TOP"),
                        ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, BAND]),
                        ("GRID", (0, 0), (-1, -1), 0.3, LINE), ("TOPPADDING", (0, 0), (-1, -1), 1.5), ("BOTTOMPADDING", (0, 0), (-1, -1), 1.5)]))
story += [ut, Spacer(1, 5)]
story.append(Paragraph("Negozio di prova: <b>Negozio Test</b>, Via Torino 40, Milano (verificato, partner, punto d'incontro sicuro), titolare test.negozio, QR <b>/s/negozio-test-milano</b>.", st["body"]))
story.append(Spacer(1, 2))
story.append(CondPageBreak(45 * mm))
story.append(Paragraph("Come segnalare un bug", st["h2"]))
for p in ["Per ogni KO indicare: <b>ID del caso</b>, utente usato, dispositivo e browser, lingua, passi eseguiti, risultato ottenuto e atteso, screenshot o video, data e ora (per trovare l'evento nei log).",
          "Gravità: <b>Bloccante</b> (funzione inutilizzabile o dati sbagliati/esposti), <b>Alta</b> (funzione principale errata), <b>Media</b> (errore con aggiramento), <b>Bassa</b> (grafica o testi).",
          "Tutto ciò che espone dati personali (email, CAP, età di un minorenne, posizione precisa) o permette di aggirare le regole sui minorenni è sempre <b>Bloccante</b>."]:
    story += [Paragraph(p, st["body"]), Spacer(1, 2)]
story.append(Spacer(1, 8))

# ---------------- Novità
story.append(CondPageBreak(90 * mm))
story.append(Paragraph("Novità di questa versione", st["h1"]))
story.append(Paragraph("Casi nuovi o modificati dagli ultimi sviluppi: un gioco alla volta (niente \"Tutti\"), ricerca carte nel catalogo locale e più tollerante, carosello della home stabile, carte della wishlist in cima in Esplora, recupero del catalogo al primo avvio e a mano.", st["muted"]))
story.append(Spacer(1, 6))
nrows = [[Paragraph(h, st["th"]) for h in ["ID", "Stato", "Sezione / account", "Caso", "Cosa verificare"]]]
for sec, c in changed:
    label, col = TAGS[tag(c)]
    nrows.append([Paragraph(c[0], st["id"]), Paragraph(f"<font color='{col}'><b>{label}</b></font>", st["cell"]),
                  Paragraph(esc(sec["title"]), st["cell"]), Paragraph(esc(c[1]), st["cellb"]), Paragraph(esc(c[4]), st["out"])])
ntbl = Table(nrows, colWidths=[18 * mm, 24 * mm, 48 * mm, 50 * mm, W - 2 * M - 140 * mm], repeatRows=1)
ntbl.setStyle(TableStyle([("BACKGROUND", (0, 0), (-1, 0), NIGHT), ("VALIGN", (0, 0), (-1, -1), "TOP"),
                          ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, BAND]), ("GRID", (0, 0), (-1, -1), 0.3, LINE),
                          ("TOPPADDING", (0, 0), (-1, -1), 3), ("BOTTOMPADDING", (0, 0), (-1, -1), 3)]))
story += [ntbl, PageBreak()]

# ---------------- Sezioni
CW = [17 * mm, 40 * mm, 34 * mm, 78 * mm, 78 * mm]
CW.append(W - 2 * M - sum(CW))

def header_row():
    return [Paragraph(h, st["th"]) for h in ["ID", "Caso", "Utente", "Passi", "Risultato atteso", "Esito"]]

for i, s in enumerate(SECTIONS, 1):
    story.append(Paragraph(f"{i}. {esc(s['title'])} <font color='#8A5A00'>({s['code']})</font>", st["h1"]))
    story.append(Paragraph(esc(s["intro"]), st["muted"]))
    story.append(Spacer(1, 6))
    rows = [header_row()]
    styles = [("BACKGROUND", (0, 0), (-1, 0), NIGHT), ("VALIGN", (0, 0), (-1, -1), "TOP"),
              ("GRID", (0, 0), (-1, -1), 0.3, LINE), ("TOPPADDING", (0, 0), (-1, -1), 3.5), ("BOTTOMPADDING", (0, 0), (-1, -1), 3.5),
              ("LEFTPADDING", (0, 0), (-1, -1), 4), ("RIGHTPADDING", (0, 0), (-1, -1), 4)]
    band = False
    for c in s["cases"]:
        r = len(rows)
        if c[1] is None:
            rows.append([Paragraph(esc(c[0]), st["group"]), "", "", "", "", ""])
            styles += [("SPAN", (0, r), (-1, r)), ("BACKGROUND", (0, r), (-1, r), SUB)]
            band = False
            continue
        cid, title, user, steps, expected = c[:5]
        steps_p = Paragraph("<br/>".join(f"{n}. {esc(x)}" for n, x in enumerate(steps, 1)), st["cell"])
        id_html = cid if not tag(c) else f"{cid}<br/><font size='6.5' color='{TAGS[tag(c)][1]}'>{TAGS[tag(c)][0]}</font>"
        rows.append([Paragraph(id_html, st["id"]), Paragraph(esc(title), st["cellb"]), Paragraph(esc(user), st["cell"]),
                     steps_p, Paragraph(esc(expected), st["cell"]),
                     Paragraph("OK  /  KO  /  N/A<br/><br/>Note:", st["out"])])
        if band:
            styles.append(("BACKGROUND", (0, r), (-1, r), BAND))
        band = not band
    tbl = Table(rows, colWidths=CW, repeatRows=1)
    tbl.setStyle(TableStyle(styles))
    story.append(tbl)
    if i < len(SECTIONS):
        story.append(PageBreak())

# ---------------- Riepilogo esiti
story += [PageBreak(), Paragraph("Riepilogo degli esiti", st["h1"]),
          Paragraph("Da compilare a fine ciclo di test.", st["muted"]), Spacer(1, 6)]
srows = [[Paragraph(h, st["th"]) for h in ["Sezione", "Casi", "OK", "KO", "N/A", "Bug bloccanti / alti aperti"]]]
srows += [[Paragraph(f"<b>{s['code']}</b> · {esc(s['title'])}", st["cell"]),
           Paragraph(str(sum(1 for c in s['cases'] if c[1] is not None)), st["cell"]), "", "", "", ""] for s in SECTIONS]
srows.append([Paragraph("<b>Totale</b>", st["cell"]), Paragraph(f"<b>{total}</b>", st["cell"]), "", "", "", ""])
stbl = Table(srows, colWidths=[110 * mm, 20 * mm, 20 * mm, 20 * mm, 20 * mm, W - 2 * M - 190 * mm], rowHeights=[None] + [9 * mm] * (len(srows) - 1))
stbl.setStyle(TableStyle([("BACKGROUND", (0, 0), (-1, 0), NIGHT), ("GRID", (0, 0), (-1, -1), 0.3, LINE),
                          ("VALIGN", (0, 0), (-1, -1), "MIDDLE"), ("BACKGROUND", (0, -1), (-1, -1), SUB)]))
story += [stbl, Spacer(1, 14),
          Paragraph("Ciclo di test eseguito da: ______________________   Dal ____/____/______ al ____/____/______   Build / versione: ______________", st["body"])]

doc.build(story)
print("casi:", total)
