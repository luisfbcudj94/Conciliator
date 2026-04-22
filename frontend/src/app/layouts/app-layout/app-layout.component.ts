import { Component, ChangeDetectionStrategy } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { NotificationService } from '../../core/services/notification.service';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-layout',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app-layout.component.html',
  styleUrl: './app-layout.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppLayoutComponent {
  sidebarCollapsed = false;

  constructor(
    public notifications: NotificationService,
    public auth: AuthService,
  ) {}

  toggleSidebar(): void {
    this.sidebarCollapsed = !this.sidebarCollapsed;
  }

  logout(): void {
    this.auth.logout();
  }

  readonly navItems = [
    { path: '/app/dashboard', label: 'Dashboard', icon: 'bi-grid-1x2' },
    { path: '/app/upload', label: 'Upload Files', icon: 'bi-cloud-arrow-up' },
    { path: '/app/rules', label: 'Rules', icon: 'bi-sliders' },
    { path: '/app/reconciliation', label: 'Reconciliation', icon: 'bi-arrow-left-right' },
    { path: '/app/playbooks', label: 'Playbooks', icon: 'bi-journal-bookmark' },
    { path: '/app/analytics', label: 'Analytics', icon: 'bi-graph-up' },
    { path: '/app/api-keys', label: 'API Keys', icon: 'bi-key' },
    { path: '/app/integrations', label: 'Integrations', icon: 'bi-plug' },
    { path: '/app/audit', label: 'Audit Log', icon: 'bi-shield-check' },
    { path: '/app/settings', label: 'Settings', icon: 'bi-gear' },
  ];
}
