import { Component } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { NotificationService } from './core/services/notification.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent {
  sidebarCollapsed = false;

  constructor(public notifications: NotificationService) {}

  toggleSidebar(): void {
    this.sidebarCollapsed = !this.sidebarCollapsed;
  }

  readonly navItems = [
    { path: '/dashboard', label: 'Dashboard', icon: 'bi-grid-1x2' },
    { path: '/upload', label: 'Upload Files', icon: 'bi-cloud-arrow-up' },
    { path: '/rules', label: 'Rules', icon: 'bi-sliders' },
    { path: '/reconciliation', label: 'Reconciliation', icon: 'bi-arrow-left-right' },
  ];
}
