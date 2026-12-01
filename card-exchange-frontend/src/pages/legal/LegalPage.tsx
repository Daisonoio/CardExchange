import { useEffect, useState } from 'react';
import { Link, NavLink, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, Loader2 } from 'lucide-react';
import BrandLogo from '../../components/brand/BrandLogo';
import LegalBody from '../../components/legal/LegalBody';
import { legal, type LegalDocument, type LegalDocumentLink } from '../../api';
import { useFormat } from '../../i18n/format';
import { legalPath } from '../../utils/legalPath';


/**
 * Documenti legali (privacy, termini, cookie, condizioni di vendita, note legali, DSA, community, accessibilità):
 * pubblici, testi presi dal database e modificabili dall'amministrazione.
 */
export default function LegalPage({ doc }: { doc?: string }) {
  const { t, i18n } = useTranslation('legal');
  const { date } = useFormat();
  const navigate = useNavigate();
  const params = useParams<{ key: string }>();
  const key = doc ?? params.key ?? 'privacy';
  const lang = i18n.language?.startsWith('en') ? 'en' : 'it';
  const [document, setDocument] = useState<LegalDocument | null | undefined>(undefined);
  const [links, setLinks] = useState<LegalDocumentLink[]>([]);

  useEffect(() => {
    let cancelled = false;
    legal.get(key, lang).then(({ data }) => { if (!cancelled) setDocument(data); }).catch(() => { if (!cancelled) setDocument(null); });
    return () => { cancelled = true; };
  }, [key, lang]);
  useEffect(() => {
    legal.list(lang).then(({ data }) => setLinks(data)).catch(() => setLinks([]));
  }, [lang]);

  return (
    <div className="min-h-screen bg-surface-dark">
      <header className="bg-surface-card border-b border-border">
        <div className="max-w-2xl mx-auto px-4 h-14 flex items-center justify-between gap-3">
          <button onClick={() => (window.history.length > 1 ? navigate(-1) : navigate('/'))} className="inline-flex items-center gap-1.5 text-sm font-semibold text-primary">
            <ArrowLeft size={16} /> {t('back')}
          </button>
          <Link to="/" aria-label="CardExchange"><BrandLogo layout="horizontal" theme="dark" height={28} title="" /></Link>
        </div>
      </header>
      <main className="max-w-2xl mx-auto px-4 py-8 space-y-6">
        <nav className="flex flex-wrap gap-2" aria-label={t('documents')}>
          {links.map((l) => (
            <NavLink key={l.key} to={legalPath(l.key)} className={() => `px-3 py-1.5 rounded-full text-sm font-semibold ${l.key === key ? 'bg-primary text-on-primary' : 'bg-surface-card border border-border text-text-secondary'}`}>
              {l.title}
            </NavLink>
          ))}
        </nav>
        {document === undefined ? (
          <div className="flex justify-center py-12"><Loader2 className="animate-spin text-primary" /></div>
        ) : document === null ? (
          <p className="text-text-secondary">{t('notFound')}</p>
        ) : (
          <article className="space-y-4">
            <div>
              <h1 className="text-3xl font-extrabold text-text">{document.title}</h1>
              <p className="text-sm text-text-muted mt-1">{t('updatedVersion', { date: date(document.updatedAt), version: document.version })}</p>
              {document.hasPlaceholders && <p className="mt-3 text-sm p-3 rounded-xl bg-amber-50 text-amber-800">{t('draft')}</p>}
            </div>
            <LegalBody body={document.body} />
          </article>
        )}
      </main>
    </div>
  );
}
