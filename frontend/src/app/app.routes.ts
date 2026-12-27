import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { adminGuard, authGuard, guestGuard, HOME_URL } from './core/auth/guards';

/** Home when signed in, otherwise the login page. */
const homeOrLogin = () => (inject(AuthService).isLoggedIn() ? HOME_URL : '/login');

/** Every page is lazy-loaded; `title` becomes "<title> · PaperTrade" (see PageTitleStrategy). */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: homeOrLogin },
  {
    path: 'login',
    title: 'Sign in',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'register',
    title: 'Create account',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/register-page').then((m) => m.RegisterPage),
  },
  {
    path: 'market',
    title: 'Market',
    canActivate: [authGuard],
    loadComponent: () => import('./features/market/market-page').then((m) => m.MarketPage),
  },
  {
    path: 'market/:symbol',
    title: 'ETF details',
    canActivate: [authGuard],
    loadComponent: () => import('./features/market/etf-detail-page').then((m) => m.EtfDetailPage),
  },
  {
    path: 'choose',
    title: 'Help me choose',
    canActivate: [authGuard],
    loadComponent: () => import('./features/choose/choose-page').then((m) => m.ChoosePage),
  },
  {
    path: 'portfolio',
    title: 'Portfolio',
    canActivate: [authGuard],
    loadComponent: () => import('./features/portfolio/portfolio-page').then((m) => m.PortfolioPage),
  },
  {
    path: 'portfolio/trades',
    title: 'Trade history',
    canActivate: [authGuard],
    loadComponent: () => import('./features/portfolio/trades-page').then((m) => m.TradesPage),
  },
  {
    path: 'portfolio/what-if',
    title: 'What if',
    canActivate: [authGuard],
    loadComponent: () => import('./features/what-if/what-if-page').then((m) => m.WhatIfPage),
  },
  {
    path: 'time-machine',
    title: 'Time machine',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/time-machine/simulations-page').then((m) => m.SimulationsPage),
  },
  {
    path: 'time-machine/:id',
    title: 'Simulation',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/time-machine/simulation-page').then((m) => m.SimulationPage),
  },
  {
    path: 'strategies',
    title: 'Strategy simulator',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/strategies/strategies-page').then((m) => m.StrategiesPage),
  },
  {
    path: 'admin',
    title: 'Admin',
    canActivate: [adminGuard],
    loadComponent: () => import('./features/admin/admin-page').then((m) => m.AdminPage),
  },
  { path: '**', redirectTo: homeOrLogin },
];
