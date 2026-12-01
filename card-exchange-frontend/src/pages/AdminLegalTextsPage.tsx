import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, Eye, FilePlus, Loader2, Save } from 'lucide-react';
import { legal, type LegalTextRow } from '../api';
import LegalBody from '../components/legal/LegalBody';
import Button from '../components/ui/Button';
import { useFormat } from '../i18n/format';
import { apiErrorMessage } from '../utils/apiError';

type Kind = LegalTextRow['kind'];

/**
 * Amministrazione dei testi legali (tabella LegalTexts): documenti, dati del titolare e brevi testi.
 * "Salva" corregge la versione aperta; "Nuova versione" ne crea una nuova lasciando lo storico
 * (per i termini d'uso una nuova versione chiede a tutti di accettarli di nuovo).
 */
export default function AdminLegalTextsPage() {
  const { t } = useTranslation('admin');
  const { dateTime } = useFormat();
  const navigate = useNavigate();
  const [rows, setRows] = useState<LegalTextRow[] | null>(null);
  const [kind, setKind] = useState<Kind>('document');
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [draft, setDraft] = useState<LegalTextRow | null>(null);
  const [newVersion, setNewVersion] = useState('');
  const [preview, setPreview] = useState(false);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);

  const load = useCallback(() => legal.adminList().then(({ data }) => setRows(data)).catch(() => setRows([])), []);
  useEffect(() => { load(); }, [load]);

  // Una riga per chiave e lingua (la versione più recente); le precedenti si vedono nello storico
  const groups = useMemo(() => {
    const map = new Map<string, LegalTextRow[]>();
    for (const r of (rows ?? []).filter((x) => x.kind === kind)) {
      const k = `${r.key}|${r.language}`;
      map.set(k, [...(map.get(k) ?? []), r]);
    }
    return [...map.values()].map((list) => list.sort((a, b) => b.updatedAt.localeCompare(a.updatedAt)));
  }, [rows, kind]);

  const open = (r: LegalTextRow) => { setSelectedId(r.id); setDraft({ ...r }); setNewVersion(''); setPreview(false); setMessage(null); };
  const history = draft ? (rows ?? []).filter((r) => r.key === draft.key && r.language === draft.language).sort((a, b) => b.updatedAt.localeCompare(a.updatedAt)) : [];

  const run = async (fn: () => Promise<unknown>, ok: string) => {
    setBusy(true);
    setMessage(null);
    try {
      await fn();
      await load();
      setMessage({ ok: true, text: ok });
    } catch (err) {
      setMessage({ ok: false, text: apiErrorMessage(err, t('legal.error')) });
    } finally {
      setBusy(false);
    }
  };

  const save = () => draft && run(() => legal.adminUpdate(draft.id, {
    title: draft.title, body: draft.body, isPublished: draft.isPublished, showInFooter: draft.showInFooter, sortOrder: draft.sortOrder,
  }), t('legal.saved'));

  const createVersion = () => draft && newVersion.trim() && run(async () => {
    const { data } = await legal.adminCreate({ ...draft, version: newVersion.trim(), isPublished: true });
    setSelectedId(data.id);
    setDraft(data);
    setNewVersion('');
  }, t('legal.versionCreated'));

  return (
    <div className="pb-24 space-y-4 max-w-4xl">
      <div className="flex items-center gap-3">
        <button onClick={() => navigate(-1)} aria-label={t('common:actions.back')} className="w-9 h-9 rounded-full bg-surface-card border border-border flex items-center justify-center shrink-0"><ArrowLeft size={18} /></button>
        <div>
          <h1 className="text-xl font-bold text-text">{t('legal.title')}</h1>
          <p className="text-xs text-text-secondary">{t('legal.subtitle')}</p>
        </div>
      </div>

      <div className="flex rounded-xl border border-border overflow-hidden bg-surface-card" role="tablist">
        {(['document', 'value', 'snippet'] as Kind[]).map((k) => (
          <button key={k} type="button" role="tab" aria-selected={kind === k} onClick={() => { setKind(k); setDraft(null); setSelectedId(null); }}
            className={`flex-1 py-2 text-sm font-medium ${kind === k ? 'bg-primary text-on-primary' : 'text-text-secondary'}`}>{t(`legal.kinds.${k}`)}</button>
        ))}
      </div>
      <p className="text-xs text-text-muted">{t(`legal.kindHints.${kind}`)}</p>

      {rows === null ? <div className="flex justify-center py-10"><Loader2 className="animate-spin text-primary" /></div> : (
        <div className="grid md:grid-cols-[260px_1fr] gap-4">
          <ul className="space-y-1.5">
            {groups.map(([current]) => (
              <li key={`${current.key}-${current.language}`}>
                <button type="button" onClick={() => open(current)}
                  className={`w-full text-left p-2.5 rounded-xl border text-sm ${draft && draft.key === current.key && draft.language === current.language ? 'border-primary bg-primary/10' : 'border-border bg-surface-card hover:border-primary/40'}`}>
                  <span className="flex items-center gap-2">
                    <span className="font-semibold text-text truncate flex-1">{kind === 'value' ? current.key : current.title}</span>
                    <span className="text-[10px] uppercase font-bold text-text-muted">{current.language}</span>
                  </span>
                  <span className="block text-[11px] text-text-muted truncate">
                    {kind === 'value' ? current.body : `${current.key} · v${current.version}`}{!current.isPublished && ` · ${t('legal.unpublished')}`}
                  </span>
                </button>
              </li>
            ))}
          </ul>

          {draft ? (
            <div className="space-y-3 p-4 rounded-2xl bg-surface-card border border-border">
              <p className="text-xs text-text-muted">{draft.key} · {draft.language.toUpperCase()} · v{draft.version} · {t('legal.updatedAt', { when: dateTime(draft.updatedAt) })}</p>
              {kind !== 'value' && (
                <label className="block text-xs font-semibold text-text-secondary">{t('legal.fields.title')}
                  <input value={draft.title} onChange={(e) => setDraft({ ...draft, title: e.target.value })} maxLength={200}
                    className="mt-1 w-full px-3 py-2 rounded-xl border border-border text-sm font-normal" />
                </label>
              )}
              <div className="flex items-center justify-between">
                <span className="text-xs font-semibold text-text-secondary">{kind === 'value' ? t('legal.fields.value') : t('legal.fields.body')}</span>
                {kind === 'document' && (
                  <button type="button" onClick={() => setPreview((p) => !p)} className="inline-flex items-center gap-1 text-xs font-semibold text-primary"><Eye size={13} /> {preview ? t('legal.edit') : t('legal.preview')}</button>
                )}
              </div>
              {preview ? (
                <div className="p-3 rounded-xl border border-border max-h-[60vh] overflow-y-auto"><LegalBody body={draft.body} /></div>
              ) : (
                <textarea value={draft.body} onChange={(e) => setDraft({ ...draft, body: e.target.value })} rows={kind === 'document' ? 18 : 3}
                  className="w-full px-3 py-2 rounded-xl border border-border text-sm font-mono leading-relaxed" />
              )}
              {kind === 'document' && <p className="text-[11px] text-text-muted">{t('legal.formatHint')}</p>}
              <div className="flex flex-wrap gap-4 text-sm">
                <label className="flex items-center gap-2"><input type="checkbox" className="accent-primary" checked={draft.isPublished} onChange={(e) => setDraft({ ...draft, isPublished: e.target.checked })} /> {t('legal.fields.published')}</label>
                {kind === 'document' && (
                  <>
                    <label className="flex items-center gap-2"><input type="checkbox" className="accent-primary" checked={draft.showInFooter} onChange={(e) => setDraft({ ...draft, showInFooter: e.target.checked })} /> {t('legal.fields.footer')}</label>
                    <label className="flex items-center gap-2">{t('legal.fields.order')}
                      <input type="number" value={draft.sortOrder} onChange={(e) => setDraft({ ...draft, sortOrder: Number(e.target.value) || 0 })} className="w-20 px-2 py-1 rounded-lg border border-border" />
                    </label>
                  </>
                )}
              </div>
              {selectedId !== history[0]?.id && <p className="text-xs text-amber-700">{t('legal.oldVersion')}</p>}
              <div className="flex flex-wrap gap-2">
                <Button size="sm" onClick={save} isLoading={busy}><Save size={14} /> {t('legal.save')}</Button>
                {kind === 'document' && (
                  <span className="flex items-center gap-2">
                    <input value={newVersion} onChange={(e) => setNewVersion(e.target.value)} placeholder={t('legal.newVersionPlaceholder')} maxLength={20}
                      className="w-32 px-2 py-1.5 rounded-lg border border-border text-sm" />
                    <Button size="sm" variant="outline" onClick={createVersion} disabled={busy || !newVersion.trim()}><FilePlus size={14} /> {t('legal.newVersion')}</Button>
                  </span>
                )}
              </div>
              {draft.requiresAcceptance && <p className="text-[11px] text-text-muted">{t('legal.acceptanceHint')}</p>}
              {message && <p role="status" className={`text-sm ${message.ok ? 'text-green-700' : 'text-danger'}`}>{message.text}</p>}
              {history.length > 1 && (
                <div className="pt-2 border-t border-border">
                  <p className="text-xs font-semibold text-text-secondary mb-1">{t('legal.history')}</p>
                  <ul className="space-y-1">
                    {history.map((h) => (
                      <li key={h.id}>
                        <button type="button" onClick={() => open(h)} className={`text-xs ${h.id === selectedId ? 'text-primary font-semibold' : 'text-text-secondary hover:text-text'}`}>
                          v{h.version} · {dateTime(h.updatedAt)}{!h.isPublished && ` · ${t('legal.unpublished')}`}
                        </button>
                      </li>
                    ))}
                  </ul>
                </div>
              )}
            </div>
          ) : <p className="text-sm text-text-muted">{t('legal.pick')}</p>}
        </div>
      )}
    </div>
  );
}
