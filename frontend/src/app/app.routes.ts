import { Routes } from '@angular/router';

/** Every page is lazy-loaded; `title` becomes "<title> · PaperTrade" (see PageTitleStrategy). */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'portfolio' },
  {
    path: 'login',
    title: 'Sign in',
    loadComponent: () => import('./features/auth/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'register',
    title: 'Create account',
    loadComponent: () => import('./features/auth/register-page').then((m) => m.RegisterPage),
  },
  {
    path: 'market',
    title: 'Market',
    loadComponent: () => import('./features/market/market-page').then((m) => m.MarketPage),
  },
  {
    path: 'market/:symbol',
    title: 'ETF details',
    loadComponent: () => import('./features/market/etf-detail-page').then((m) => m.EtfDetailPage),
  },
  {
    path: 'portfolio',
    title: 'Portfolio',
    loadComponent: () => import('./features/portfolio/portfolio-page').then((m) => m.PortfolioPage),
  },
  {
    path: 'portfolio/trades',
    title: 'Trade history',
    loadComponent: () => import('./features/portfolio/trades-page').then((m) => m.TradesPage),
  },
  {
    path: 'time-machine',
    title: 'Time machine',
    loadComponent: () =>
      import('./features/time-machine/simulations-page').then((m) => m.SimulationsPage),
  },
  {
    path: 'time-machine/:id',
    title: 'Simulation',
    loadComponent: () =>
      import('./features/time-machine/simulation-page').then((m) => m.SimulationPage),
  },
  {
    path: 'strategies',
    title: 'Strategy simulator',
    loadComponent: () =>
      import('./features/strategies/strategies-page').then((m) => m.StrategiesPage),
  },
  {
    path: 'admin',
    title: 'Admin',
    loadComponent: () => import('./features/admin/admin-page').then((m) => m.AdminPage),
  },
  { path: '**', redirectTo: 'portfolio' },
];
