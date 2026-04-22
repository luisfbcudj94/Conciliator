import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./layouts/landing-layout/landing-layout.component').then(m => m.LandingLayoutComponent),
    children: [
      {
        path: '',
        loadComponent: () =>
          import('./features/landing/landing-page.component').then(m => m.LandingPageComponent),
      },
    ],
  },
  {
    path: 'auth/callback',
    loadComponent: () =>
      import('./features/auth/callback/auth-callback.component').then(m => m.AuthCallbackComponent),
  },
  {
    path: 'app',
    loadComponent: () =>
      import('./layouts/app-layout/app-layout.component').then(m => m.AppLayoutComponent),
    canActivate: [authGuard],
    children: [
      {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full',
      },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent),
      },
      {
        path: 'upload',
        loadComponent: () =>
          import('./features/upload/ui/upload-wizard/upload-wizard.component').then(m => m.UploadWizardComponent),
      },
      {
        path: 'rules',
        loadComponent: () =>
          import('./features/rules/ui/rule-list/rule-list.component').then(m => m.RuleListComponent),
      },
      {
        path: 'reconciliation/:jobId',
        loadComponent: () =>
          import('./features/reconciliation/ui/reconciliation-results/reconciliation-results.component').then(m => m.ReconciliationResultsComponent),
      },
      {
        path: 'reconciliation',
        loadComponent: () =>
          import('./features/reconciliation/ui/reconciliation-runner/reconciliation-runner.component').then(m => m.ReconciliationRunnerComponent),
      },
      {
        path: 'settings',
        loadComponent: () =>
          import('./features/settings/settings.component').then(m => m.SettingsComponent),
      },
      {
        path: 'audit',
        loadComponent: () =>
          import('./features/audit/audit-log.component').then(m => m.AuditLogComponent),
      },
      {
        path: 'api-keys',
        loadComponent: () =>
          import('./features/api-keys/api-keys.component').then(m => m.ApiKeysComponent),
      },
      {
        path: 'playbooks',
        loadComponent: () =>
          import('./features/playbooks/playbooks.component').then(m => m.PlaybooksComponent),
      },
      {
        path: 'analytics',
        loadComponent: () =>
          import('./features/analytics/analytics-dashboard.component').then(m => m.AnalyticsDashboardComponent),
      },
      {
        path: 'integrations',
        loadComponent: () =>
          import('./features/integrations/integrations.component').then(m => m.IntegrationsComponent),
      },
    ],
  },
];
