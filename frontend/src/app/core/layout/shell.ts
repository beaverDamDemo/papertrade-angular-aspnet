import { BreakpointObserver } from '@angular/cdk/layout';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { LoadingTracker } from './loading';
import { APP_NAME } from './page-title-strategy';

export interface NavLink {
  path: string;
  label: string;
  icon: string;
}

/** Toolbar links on wide screens, a side drawer on narrow ones; footer disclaimer below every page. */
@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatSidenavModule,
    MatListModule,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatProgressBarModule,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly appName = APP_NAME;
  protected readonly loading = inject(LoadingTracker);

  /** Below this width the nav links move into the drawer. */
  static readonly narrowQuery = '(max-width: 959.98px)';

  protected readonly narrow = toSignal(
    inject(BreakpointObserver)
      .observe(Shell.narrowQuery)
      .pipe(map((state) => state.matches)),
    { initialValue: false },
  );

  protected readonly auth = inject(AuthService);

  /** Signed out: no app links (every page needs an account). Admin link for admins only. */
  protected readonly links = computed<NavLink[]>(() => {
    if (!this.auth.isLoggedIn()) return [];
    const links: NavLink[] = [
      { path: '/market', label: 'Market', icon: 'show_chart' },
      { path: '/choose', label: 'Help me choose', icon: 'explore' },
      { path: '/portfolio', label: 'Portfolio', icon: 'account_balance_wallet' },
      { path: '/time-machine', label: 'Time machine', icon: 'history' },
      { path: '/strategies', label: 'Strategies', icon: 'insights' },
    ];
    if (this.auth.isAdmin()) links.push({ path: '/admin', label: 'Admin', icon: 'admin_panel_settings' });
    return links;
  });
}
