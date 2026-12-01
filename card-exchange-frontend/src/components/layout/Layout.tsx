import { Suspense } from 'react';
import PageLoader from '../ui/PageLoader';
import { Outlet, Navigate, useLocation } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';
import TopBar from './TopBar';
import BottomNav from './BottomNav';
import GameSelector from './GameSelector';
import MobileHeader from './MobileHeader';
import VerifyEmailBanner from './VerifyEmailBanner';
import AgeGate from './AgeGate';
import TermsUpdateGate from '../legal/TermsUpdateGate';
import ConnectionErrorScreen from './ConnectionErrorScreen';
import TradeOutcomePrompt from '../trades/TradeOutcomePrompt';

export default function Layout() {
  const { isAuthenticated, isLoading, user, connectionError, retryConnection } = useAuth();
  const { pathname } = useLocation();
  // Pagine a schermo intero (chat): occupano esattamente lo spazio tra le barre, senza scorrere la pagina
  const fullHeight = pathname.startsWith('/chat');

  if (isLoading) {
    return (
      <div className="flex items-center justify-center min-h-screen">
        <div className="w-8 h-8 border-3 border-primary border-t-transparent rounded-full animate-spin" />
      </div>
    );
  }

  // Sessione ancora valida ma server irraggiungibile: niente rimando al login
  if (!isAuthenticated && connectionError) {
    return <ConnectionErrorScreen onRetry={retryConnection} />;
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }

  // Account creati prima del controllo dell'età: data di nascita obbligatoria prima di continuare
  if (user?.birthDateRequired) {
    return <AgeGate />;
  }

  return (
    <TermsUpdateGate>
    <div className={`flex flex-col ${fullHeight ? 'h-[100dvh] overflow-hidden' : 'min-h-screen'}`}>
      {/* Sfondo decorativo dell'app: i due cerchi del marchio, fissi e dietro a tutto */}
      <div aria-hidden="true" className="fixed inset-0 -z-10 overflow-hidden pointer-events-none">
        {/* Sotto la barra in alto e i filtri dei giochi, così si vedono interi */}
        <div className="absolute top-[7rem] -right-40 w-[22rem] h-[22rem] rounded-full opacity-[0.07] blur-2xl md:-right-24 md:w-[30rem] md:h-[30rem]" style={{ background: '#f5b82e' }} />
        <div className="absolute top-[18rem] -right-6 w-48 h-48 rounded-full opacity-[0.35] blur-2xl md:top-[22rem] md:right-56 md:w-64 md:h-64" style={{ background: '#1b2d52' }} />
      </div>
      {/* Desktop nav */}
      <TopBar />
      {/* Mobile top bar with hamburger */}
      <MobileHeader />
      {/* Il filtro dei giochi non serve nella chat */}
      {!fullHeight && <GameSelector />}
      {fullHeight ? (
        // Il fondo lascia spazio alla barra in basso e al cerchio della Home che sporge sopra
        <main className="flex-1 min-h-0 flex flex-col pt-14 md:pt-0 pb-[calc(6rem+env(safe-area-inset-bottom))] md:pb-4">
          <div className="flex-1 min-h-0 flex flex-col w-full max-w-2xl md:max-w-4xl mx-auto px-3 py-3 md:px-4">
            <Suspense fallback={<PageLoader />}><Outlet /></Suspense>
          </div>
        </main>
      ) : (
        <main className="flex-1 pb-28 md:pb-4 pt-14 md:pt-0">
          {/* La Home ha il carosello: su desktop più larga, così le carte laterali si vedono intere */}
          <div className={`max-w-2xl mx-auto px-4 py-4 ${pathname === '/home' ? 'md:max-w-5xl' : ''}`}>
            <Suspense fallback={<PageLoader />}><Outlet /></Suspense>
          </div>
        </main>
      )}
      <BottomNav />
      {/* Avviso flottante: non occupa spazio nella pagina */}
      <VerifyEmailBanner />
      {/* Scambi accettati da confermare: popup in coda a ogni apertura del sito */}
      <TradeOutcomePrompt />
    </div>
    </TermsUpdateGate>
  );
}
