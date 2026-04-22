import { Component, OnInit, signal, ChangeDetectionStrategy, inject } from '@angular/core';
import { DecimalPipe, DatePipe } from '@angular/common';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/auth/auth.service';

interface TenantInfo {
  name: string;
  plan: string;
  subscriptionStatus: string;
  ownerEmail: string;
  trialEndsAt?: string;
}

interface UsageInfo {
  period: string;
  plan: string;
  usage: { rowsProcessed: number; filesUploaded: number; jobsRun: number; storageBytesUsed: number };
  limits: { maxRowsPerMonth: number; maxFileSizeBytes: number; maxConcurrentJobs: number; maxUsers: number; hasExport: boolean; hasApiAccess: boolean };
}

interface TeamMember {
  id: string;
  email: string;
  displayName: string;
  role: string;
  lastLoginAt?: string;
}

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [DecimalPipe, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="container-fluid">
      <h4 class="fw-bold mb-4">Settings</h4>

      <!-- Tab Navigation -->
      <ul class="nav nav-tabs mb-4">
        <li class="nav-item">
          <button class="nav-link" [class.active]="activeTab() === 'billing'" (click)="activeTab.set('billing')">
            <i class="bi bi-credit-card me-1"></i> Plan & Billing
          </button>
        </li>
        <li class="nav-item">
          <button class="nav-link" [class.active]="activeTab() === 'team'" (click)="activeTab.set('team')">
            <i class="bi bi-people me-1"></i> Team
          </button>
        </li>
        <li class="nav-item">
          <button class="nav-link" [class.active]="activeTab() === 'webhooks'" (click)="activeTab.set('webhooks')">
            <i class="bi bi-broadcast me-1"></i> Webhooks
          </button>
        </li>
        <li class="nav-item">
          <button class="nav-link" [class.active]="activeTab() === 'notifications'" (click)="activeTab.set('notifications')">
            <i class="bi bi-bell me-1"></i> Notifications
          </button>
        </li>
      </ul>

      <!-- Plan & Billing Tab -->
      @if (activeTab() === 'billing') {
        <div class="row g-4">
          @if (tenant(); as t) {
            <div class="col-md-6">
              <div class="card border-0 shadow-sm">
                <div class="card-body">
                  <h6 class="fw-semibold mb-3">Current Plan</h6>
                  <div class="d-flex align-items-center gap-3 mb-3">
                    <span class="badge bg-primary fs-6 px-3 py-2">{{ t.plan }}</span>
                    <span class="badge" [class.bg-success]="t.subscriptionStatus === 'Active'"
                          [class.bg-warning]="t.subscriptionStatus === 'Trialing'"
                          [class.bg-danger]="t.subscriptionStatus === 'PastDue' || t.subscriptionStatus === 'Canceled'">
                      {{ t.subscriptionStatus }}
                    </span>
                  </div>
                  @if (t.trialEndsAt) {
                    <p class="text-muted small mb-3">Trial ends: {{ t.trialEndsAt | date:'mediumDate' }}</p>
                  }
                  <div class="d-flex gap-2">
                    <button class="btn btn-primary btn-sm" (click)="upgradePlan()">
                      <i class="bi bi-arrow-up-circle me-1"></i> Upgrade Plan
                    </button>
                    <button class="btn btn-outline-secondary btn-sm" (click)="manageBilling()">
                      <i class="bi bi-gear me-1"></i> Manage Billing
                    </button>
                  </div>
                </div>
              </div>
            </div>
          }

          @if (usage(); as u) {
            <div class="col-md-6">
              <div class="card border-0 shadow-sm">
                <div class="card-body">
                  <h6 class="fw-semibold mb-3">Usage This Month ({{ u.period }})</h6>
                  <div class="mb-3">
                    <div class="d-flex justify-content-between small mb-1">
                      <span>Rows Processed</span>
                      <span>{{ u.usage.rowsProcessed | number }} / {{ u.limits.maxRowsPerMonth | number }}</span>
                    </div>
                    <div class="progress" style="height: 6px;">
                      <div class="progress-bar" [style.width.%]="(u.usage.rowsProcessed / u.limits.maxRowsPerMonth) * 100"></div>
                    </div>
                  </div>
                  <div class="row g-3 small">
                    <div class="col-6">
                      <div class="text-muted">Files Uploaded</div>
                      <div class="fw-bold">{{ u.usage.filesUploaded }}</div>
                    </div>
                    <div class="col-6">
                      <div class="text-muted">Jobs Run</div>
                      <div class="fw-bold">{{ u.usage.jobsRun }}</div>
                    </div>
                    <div class="col-6">
                      <div class="text-muted">Max Concurrent Jobs</div>
                      <div class="fw-bold">{{ u.limits.maxConcurrentJobs }}</div>
                    </div>
                    <div class="col-6">
                      <div class="text-muted">Export</div>
                      <div class="fw-bold">{{ u.limits.hasExport ? 'Enabled' : 'Upgrade Required' }}</div>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          }
        </div>
      }

      <!-- Team Tab -->
      @if (activeTab() === 'team') {
        <div class="card border-0 shadow-sm">
          <div class="card-body">
            <div class="d-flex justify-content-between align-items-center mb-3">
              <h6 class="fw-semibold mb-0">Team Members</h6>
            </div>
            <table class="table table-sm">
              <thead>
                <tr><th>Name</th><th>Email</th><th>Role</th><th>Last Login</th></tr>
              </thead>
              <tbody>
                @for (member of team(); track member.id) {
                  <tr>
                    <td>{{ member.displayName }}</td>
                    <td>{{ member.email }}</td>
                    <td><span class="badge bg-secondary">{{ member.role }}</span></td>
                    <td class="text-muted small">{{ member.lastLoginAt || 'Never' }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      }

      <!-- Webhooks Tab -->
      @if (activeTab() === 'webhooks') {
        <div class="card border-0 shadow-sm">
          <div class="card-body">
            <div class="d-flex justify-content-between align-items-center mb-3">
              <h6 class="fw-semibold mb-0">Webhook Endpoints</h6>
              <button class="btn btn-primary btn-sm" (click)="showWebhookForm.set(true)">
                <i class="bi bi-plus me-1"></i> Add Webhook
              </button>
            </div>
            @if (webhooks().length === 0) {
              <p class="text-muted text-center py-4">No webhooks configured. Add one to receive event notifications via HTTP.</p>
            }
            @for (wh of webhooks(); track wh.id) {
              <div class="d-flex justify-content-between align-items-center border-bottom py-2">
                <div>
                  <code class="small">{{ wh.url }}</code>
                  <div class="small text-muted">Events: {{ wh.events.join(', ') }}</div>
                </div>
                <button class="btn btn-outline-danger btn-sm" (click)="deleteWebhook(wh.id)">
                  <i class="bi bi-trash"></i>
                </button>
              </div>
            }
          </div>
        </div>
      }

      <!-- Notifications Tab -->
      @if (activeTab() === 'notifications') {
        <div class="card border-0 shadow-sm">
          <div class="card-body">
            <h6 class="fw-semibold mb-3">Email Notification Preferences</h6>
            <p class="text-muted small">Configure when and where to receive email alerts about your reconciliation jobs.</p>
            <div class="alert alert-info small">
              <i class="bi bi-info-circle me-1"></i>
              Email notifications require a SendGrid API key configured on the backend.
              Webhook notifications work immediately.
            </div>
          </div>
        </div>
      }
    </div>
  `,
})
export class SettingsComponent implements OnInit {
  activeTab = signal('billing');
  tenant = signal<TenantInfo | null>(null);
  usage = signal<UsageInfo | null>(null);
  team = signal<TeamMember[]>([]);
  webhooks = signal<any[]>([]);
  showWebhookForm = signal(false);

  private api = inject(ApiService);
  auth = inject(AuthService);

  ngOnInit(): void {
    this.api.get<TenantInfo>('tenants/me').subscribe({ next: (t: TenantInfo) => this.tenant.set(t) });
    this.api.get<UsageInfo>('tenants/usage').subscribe({ next: (u: UsageInfo) => this.usage.set(u) });
    this.api.get<TeamMember[]>('tenants/users').subscribe({ next: (t: TeamMember[]) => this.team.set(t) });
    this.api.get<any[]>('webhooks').subscribe({ next: (w: any[]) => this.webhooks.set(w) });
  }

  upgradePlan(): void {
    this.api.post<{ url: string }>('billing/checkout', { plan: 'Pro' }).subscribe({
      next: (res: { url: string }) => window.location.href = res.url,
    });
  }

  manageBilling(): void {
    this.api.post<{ url: string }>('billing/portal', {}).subscribe({
      next: (res: { url: string }) => window.location.href = res.url,
    });
  }

  deleteWebhook(id: string): void {
    this.api.delete<void>(`webhooks/${id}`).subscribe({
      next: () => this.webhooks.update(list => list.filter((w: any) => w.id !== id)),
    });
  }
}
