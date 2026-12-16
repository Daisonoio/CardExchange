import { useEffect, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowDown, ArrowLeft, ArrowUp, Check, Copy, ExternalLink, LayoutGrid, Loader2, Search, X } from 'lucide-react';
import { storeShowcase } from '../api';
import type { StoreShowcaseEdit, StoreShowcaseStats } from '../types';
import { conditionLabel } from '../types';
import { useFormat } from '../i18n/format';
import { apiErrorMessage } from '../utils/apiError';
import BackButton from '../components/ui/BackButton';
import Button from '../components/ui/Button';
import EmptyState from '../components/ui/EmptyState';
import QrPoster from '../components/qr/QrPoster';

/** Copia un testo e mostra "Copiato" per un paio di secondi. */
function CopyButton({ text, label }: { text: string; label: string }) {
  const { t } = useTranslation('showcase');
  const [done, setDone] = useState(false);
  return (
    <Button size="sm" variant="outline" onClick={async () => {
      try { await navigator.clipboard.writeText(text); setDone(true); setTimeout(() => setDone(false), 2000); } catch { /* copia non disponibile */ }
    }}>
      {done ? <Check size={14} /> : <Copy size={14} />} {done ? t('store.copied') : label}
    </Button>
  );
}

/**
 * Vetrina del negozio (/stores/:id/vetrina): il titolare sceglie fino a 20 carte tra quelle disponibili, e ottiene
 * link, QR e riquadro da incollare nel proprio sito. "Prenota e ritira" porta i visitatori su CardExchange.
 */
export default function StoreShowcasePage() {
  const { t } = useTranslation('showcase');
  const { id } = useParams<{ id: string }>();
  const storeId = Number(id);
  const { euro } = useFormat();
  const [data, setData] = useState<StoreShowcaseEdit | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [slug, setSlug] = useState('');
  const [name, setName] = useState('');
  const [bio, setBio] = useState('');
  const [selected, setSelected] = useState<number[]>([]);
  const [filter, setFilter] = useState('');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const [published, setPublished] = useState<string | null>(null);
  const [stats, setStats] = useState<StoreShowcaseStats | null>(null);
  const [theme, setTheme] = useState<'light' | 'dark'>('light');

  useEffect(() => {
    storeShowcase.mine(storeId).then(({ data }) => {
      setData(data);
      setSlug(data.slug);
      setName(data.displayName);
      setBio(data.bio ?? '');
      setSelected(data.featuredCardIds.filter((x) => data.cards.some((c) => c.id === x)));
      setPublished(data.exists ? data.slug : null);
    }).catch((err) => setError(apiErrorMessage(err, t('store.loadError'))));
    storeShowcase.stats(storeId).then(({ data }) => setStats(data)).catch(() => setStats(null));
  }, [storeId, t]);

  const byId = useMemo(() => new Map((data?.cards ?? []).map((c) => [c.id, c])), [data]);
  const max = data?.maxFeatured ?? 20;
  const visible = useMemo(() => {
    const q = filter.trim().toLowerCase();
    return (data?.cards ?? []).filter((c) => !selected.includes(c.id) && (!q || c.name.toLowerCase().includes(q) || (c.setName ?? '').toLowerCase().includes(q))).slice(0, 60);
  }, [data, selected, filter]);

  if (error) return <EmptyState icon={LayoutGrid} title={error} />;
  if (!data) return <div className="flex justify-center py-16"><Loader2 className="animate-spin text-primary" /></div>;

  const move = (i: number, d: -1 | 1) => setSelected((prev) => {
    const next = [...prev];
    const j = i + d;
    if (j < 0 || j >= next.length) return prev;
    [next[i], next[j]] = [next[j], next[i]];
    return next;
  });

  const save = async () => {
    setBusy(true);
    setMessage(null);
    try {
      const { data: r } = await storeShowcase.save(storeId, { slug: slug.trim().toLowerCase(), displayName: name.trim(), bio: bio.trim() || null, featuredCardIds: selected });
      setPublished(r.slug);
      setMessage({ ok: true, text: t('store.saved') });
    } catch (err) {
      setMessage({ ok: false, text: apiErrorMessage(err, t('store.saveFailed')) });
    } finally {
      setBusy(false);
    }
  };

  const origin = window.location.origin;
  const link = published ? `${origin}/vetrina/${published}` : '';
  const embedSrc = published ? `${origin}/api/public/vetrina/${published}/embed${theme === 'dark' ? '?theme=dark' : ''}` : '';
  const snippet = published
    ? `<iframe src="${embedSrc}" title="${name.replace(/"/g, '&quot;')}" width="100%" height="720" style="border:0;max-width:100%" loading="lazy"></iframe>`
    : '';
  const input = 'w-full mt-1 px-3 py-2.5 rounded-xl border border-border bg-surface-dark text-text text-sm';

  return (
    <div className="max-w-2xl mx-auto space-y-4 pb-24">
      <div className="flex items-center gap-2">
        <BackButton fallback={`/stores/${storeId}`} className="p-1.5 -ml-1.5 rounded-lg hover:bg-surface-hover" aria-label={t('common:actions.back')}><ArrowLeft size={20} /></BackButton>
        <h1 className="text-xl font-bold text-text flex items-center gap-2"><LayoutGrid size={20} className="text-primary" /> {t('store.title')}</h1>
      </div>
      <p className="text-sm text-text-secondary -mt-2">{t('store.intro', { max })}</p>

      {stats && published && (
        <section className="grid grid-cols-2 gap-2">
          {[
            [t('store.stats.views'), stats.views],
            [t('store.stats.clicks'), stats.reserveClicks],
            [t('store.stats.signups'), stats.signups],
            [t('store.stats.reservations'), stats.reservations],
          ].map(([label, value]) => (
            <div key={String(label)} className="p-3 rounded-xl bg-surface-card border border-border">
              <p className="text-2xl font-bold text-text tabular-nums">{value ?? '–'}</p>
              <p className="text-xs text-text-secondary">{label}</p>
              {value == null && <p className="text-[10px] text-text-muted">{t('store.stats.fewer', { min: stats.minPeople })}</p>}
            </div>
          ))}
          <p className="col-span-2 text-[11px] text-text-muted">{t('store.stats.period', { days: stats.days })}</p>
        </section>
      )}

      <section className="p-4 rounded-2xl bg-surface-card border border-border space-y-3">
        <label className="block text-xs text-text-secondary">{t('store.name')}
          <input value={name} maxLength={60} onChange={(e) => setName(e.target.value)} className={input} />
        </label>
        <label className="block text-xs text-text-secondary">{t('store.address')}
          <span className="flex items-center gap-1 mt-1">
            <span className="text-sm text-text-muted whitespace-nowrap">/vetrina/</span>
            <input value={slug} maxLength={40} onChange={(e) => setSlug(e.target.value)} className={`${input} !mt-0`} />
          </span>
        </label>
        <label className="block text-xs text-text-secondary">{t('store.bio')}
          <textarea value={bio} maxLength={500} rows={2} onChange={(e) => setBio(e.target.value)} className={input} placeholder={t('store.bioPlaceholder')} />
        </label>
      </section>

      <section className="p-4 rounded-2xl bg-surface-card border border-border space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-sm font-bold text-text">{t('store.chosen')}</h2>
          <span className={`text-xs font-semibold ${selected.length >= max ? 'text-amber-500' : 'text-text-secondary'}`}>{selected.length}/{max}</span>
        </div>
        {selected.length === 0
          ? <p className="text-xs text-text-muted">{t('store.noneChosen')}</p>
          : (
            <ol className="space-y-1.5">
              {selected.map((cid, i) => {
                const c = byId.get(cid);
                if (!c) return null;
                return (
                  <li key={cid} className="flex items-center gap-2 p-1.5 rounded-xl bg-surface-dark">
                    <span className="w-5 text-center text-xs text-text-muted tabular-nums">{i + 1}</span>
                    {c.imageUrl ? <img src={c.imageUrl} alt="" className="w-8 h-11 rounded object-cover" /> : <div className="w-8 h-11 rounded bg-surface-card" />}
                    <div className="flex-1 min-w-0">
                      <p className="text-sm text-text truncate">{c.name}</p>
                      <p className="text-[11px] text-text-muted truncate">{c.setName}{c.priceEur != null ? ` · ${euro(c.priceEur)}` : ''}</p>
                    </div>
                    <button type="button" aria-label={t('store.up', { name: c.name })} disabled={i === 0} onClick={() => move(i, -1)} className="p-1.5 rounded-lg text-text-muted disabled:opacity-30"><ArrowUp size={15} /></button>
                    <button type="button" aria-label={t('store.down', { name: c.name })} disabled={i === selected.length - 1} onClick={() => move(i, 1)} className="p-1.5 rounded-lg text-text-muted disabled:opacity-30"><ArrowDown size={15} /></button>
                    <button type="button" aria-label={t('store.remove', { name: c.name })} onClick={() => setSelected((p) => p.filter((x) => x !== cid))} className="p-1.5 rounded-lg text-text-muted hover:text-danger"><X size={15} /></button>
                  </li>
                );
              })}
            </ol>
          )}
        <p className="text-[11px] text-text-muted">{t('store.autoHide')}</p>
      </section>

      <section className="p-4 rounded-2xl bg-surface-card border border-border space-y-3">
        <h2 className="text-sm font-bold text-text">{t('store.available', { count: data.cards.length })}</h2>
        {data.cards.length === 0
          ? <p className="text-xs text-text-muted">{t('store.noCards')}</p>
          : (
            <>
              <div className="relative">
                <Search size={15} className="absolute left-3 top-1/2 -translate-y-1/2 text-text-muted" />
                <input value={filter} onChange={(e) => setFilter(e.target.value)} placeholder={t('store.filter')} aria-label={t('store.filter')}
                  className="w-full pl-9 pr-3 py-2 rounded-xl border border-border bg-surface-dark text-text text-sm" />
              </div>
              <ul className="divide-y divide-border/60 max-h-96 overflow-y-auto">
                {visible.map((c) => (
                  <li key={c.id} className="flex items-center gap-2 py-1.5">
                    {c.imageUrl ? <img src={c.imageUrl} alt="" loading="lazy" className="w-8 h-11 rounded object-cover" /> : <div className="w-8 h-11 rounded bg-surface-dark" />}
                    <div className="flex-1 min-w-0">
                      <p className="text-sm text-text truncate">{c.name}</p>
                      <p className="text-[11px] text-text-muted truncate">{[c.setName, conditionLabel(c.condition), c.priceEur != null ? euro(c.priceEur) : null].filter(Boolean).join(' · ')}</p>
                    </div>
                    <Button size="sm" variant="outline" disabled={selected.length >= max} onClick={() => setSelected((p) => [...p, c.id])}>{t('store.add')}</Button>
                  </li>
                ))}
              </ul>
            </>
          )}
      </section>

      {message && <p role={message.ok ? 'status' : 'alert'} className={`text-sm p-3 rounded-xl ${message.ok ? 'bg-green-50 text-green-800' : 'bg-red-50 text-danger'}`}>{message.text}</p>}
      <Button className="w-full" onClick={save} isLoading={busy}>{published ? t('store.update') : t('store.publish')}</Button>

      {published && (
        <section className="p-4 rounded-2xl bg-surface-card border border-primary/40 space-y-4">
          <h2 className="text-sm font-bold text-text">{t('store.share')}</h2>
          <div className="space-y-1.5">
            <p className="text-xs font-semibold text-text-secondary">{t('store.link')}</p>
            <p className="text-sm text-text break-all">{link}</p>
            <div className="flex flex-wrap gap-2">
              <CopyButton text={link} label={t('store.copyLink')} />
              <Link to={`/vetrina/${published}?anteprima=1`} target="_blank" className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border border-border text-sm font-semibold text-primary">
                <ExternalLink size={14} /> {t('store.preview')}
              </Link>
            </div>
          </div>
          <div className="space-y-1.5">
            <p className="text-xs font-semibold text-text-secondary">{t('store.embed')}</p>
            <p className="text-[11px] text-text-muted">{t('store.embedHint')}</p>
            <div className="flex gap-2 text-xs" role="radiogroup" aria-label={t('store.theme')}>
              {(['light', 'dark'] as const).map((th) => (
                <button key={th} type="button" role="radio" aria-checked={theme === th} onClick={() => setTheme(th)}
                  className={`px-3 py-1 rounded-full border ${theme === th ? 'bg-primary text-on-primary border-primary' : 'border-border text-text-secondary'}`}>
                  {t(`store.themes.${th}`)}
                </button>
              ))}
            </div>
            <textarea readOnly value={snippet} rows={3} className={`${input} font-mono text-[11px]`} onFocus={(e) => e.currentTarget.select()} />
            <div className="flex flex-wrap gap-2">
              <CopyButton text={snippet} label={t('store.copyEmbed')} />
              <a href={embedSrc} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border border-border text-sm font-semibold text-primary">
                <ExternalLink size={14} /> {t('store.embedPreview')}
              </a>
            </div>
          </div>
          <div className="space-y-1.5">
            <p className="text-xs font-semibold text-text-secondary">{t('store.qr')}</p>
            <QrPoster url={link} title={name} cta={t('store.qrCta')} subtitle={t('store.qrSubtitle')} fileName={`vetrina-${published}`} />
          </div>
        </section>
      )}
    </div>
  );
}
