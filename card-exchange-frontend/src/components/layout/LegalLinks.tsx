import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { legal, type LegalDocumentLink } from '../../api';
import { legalPath } from '../../utils/legalPath';

let cache: { lang: string; links: LegalDocumentLink[] } | null = null;

/** Collegamenti ai documenti legali pubblicati (dal database), in fondo alle pagine. */
export default function LegalLinks({ light = false }: { light?: boolean }) {
  const { t, i18n } = useTranslation('legal');
  const lang = i18n.language?.startsWith('en') ? 'en' : 'it';
  const [links, setLinks] = useState<LegalDocumentLink[]>(cache?.lang === lang ? cache.links : []);
  useEffect(() => {
    if (cache?.lang === lang) return;
    legal.list(lang).then(({ data }) => { cache = { lang, links: data }; setLinks(data); }).catch(() => {
      // Senza server restano almeno i tre documenti principali
      setLinks([{ key: 'privacy', title: t('nav.privacy'), sortOrder: 1 }, { key: 'terms', title: t('nav.terms'), sortOrder: 2 }, { key: 'cookies', title: t('nav.cookies'), sortOrder: 3 }]);
    });
  }, [lang, t]);
  const cls = light ? 'text-white/70 hover:text-white' : 'text-text-muted hover:text-text';
  return (
    <nav aria-label={t('documents')} className="flex flex-wrap justify-center gap-x-4 gap-y-1 text-xs mt-6">
      {links.map((l) => <Link key={l.key} to={legalPath(l.key)} className={cls}>{l.title}</Link>)}
    </nav>
  );
}
