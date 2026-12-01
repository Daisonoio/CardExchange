/** Indirizzo di ogni documento legale: i tre storici hanno un percorso proprio, gli altri /legal/:chiave. */
export const legalPath = (key: string) => (['privacy', 'terms', 'cookies'].includes(key) ? `/${key}` : `/legal/${key}`);
