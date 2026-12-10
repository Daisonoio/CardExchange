# Piano di test QA: sorgenti

- `qa_cases.py`: i casi di test, per sezione (GEN comuni, poi un account alla volta, JOB tecnici in appendice).
  Ogni caso è `(id, titolo, utente, passi, risultato atteso[, "new" | "upd"])`; l'ultimo campo mette l'etichetta NUOVO/AGGIORNATO.
- `build_pdf.py`: genera il PDF (serve `reportlab` e i font DejaVu).

```
python3 docs/qa/sorgenti/build_pdf.py docs/qa/sorgenti docs/qa/CardExchange-Piano-test-QA.pdf
```

A ogni nuovo ciclo togliere le etichette "new"/"upd" dei casi già verificati.
