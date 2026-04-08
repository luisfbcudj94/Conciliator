import { Routes } from '@angular/router';

export const routes: Routes = [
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
];
