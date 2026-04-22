import { Component, OnInit, signal, ChangeDetectionStrategy, inject } from '@angular/core';
import { DatePipe, SlicePipe } from '@angular/common';
import { ApiService } from '../../core/services/api.service';

interface AuditEntry {
  id: string;
  action: string;
  resourceType: string;
  resourceId?: string;
  details?: string;
  userEmail: string;
  timestamp: string;
}

@Component({
  selector: 'app-audit-log',
  standalone: true,
  imports: [DatePipe, SlicePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="container-fluid">
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">Audit Log</h4>
          <p class="text-muted mb-0">Track all actions performed in your organization</p>
        </div>
        <div class="d-flex gap-2">
          <select class="form-select form-select-sm" style="width: auto;" (change)="filterAction($event)">
            <option value="">All Actions</option>
            @for (a of actionTypes; track a) {
              <option [value]="a">{{ a }}</option>
            }
          </select>
        </div>
      </div>

      <div class="card border-0 shadow-sm">
        <div class="card-body p-0">
          @if (entries().length === 0) {
            <div class="text-center py-5 text-muted">
              <i class="bi bi-shield-check fs-1 d-block mb-2"></i>
              <p>No audit entries found</p>
            </div>
          } @else {
            <div class="table-responsive">
              <table class="table table-hover table-sm mb-0">
                <thead class="table-light">
                  <tr>
                    <th>Timestamp</th>
                    <th>Action</th>
                    <th>Resource</th>
                    <th>User</th>
                    <th>Details</th>
                  </tr>
                </thead>
                <tbody>
                  @for (entry of entries(); track entry.id) {
                    <tr>
                      <td class="text-nowrap small">{{ entry.timestamp | date:'short' }}</td>
                      <td>
                        <span class="badge" [class]="getActionBadgeClass(entry.action)">
                          {{ entry.action }}
                        </span>
                      </td>
                      <td class="small">
                        {{ entry.resourceType }}
                        @if (entry.resourceId) {
                          <br><code class="small text-muted">{{ entry.resourceId | slice:0:12 }}...</code>
                        }
                      </td>
                      <td class="small">{{ entry.userEmail }}</td>
                      <td class="small text-muted">{{ entry.details || '—' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <div class="d-flex justify-content-between align-items-center p-3 border-top">
              <small class="text-muted">Showing {{ entries().length }} entries</small>
              <div class="btn-group btn-group-sm">
                <button class="btn btn-outline-secondary" [disabled]="currentPage() <= 1" (click)="changePage(-1)">
                  <i class="bi bi-chevron-left"></i>
                </button>
                <button class="btn btn-outline-secondary" disabled>Page {{ currentPage() }}</button>
                <button class="btn btn-outline-secondary" [disabled]="entries().length < 50" (click)="changePage(1)">
                  <i class="bi bi-chevron-right"></i>
                </button>
              </div>
            </div>
          }
        </div>
      </div>
    </div>
  `,
})
export class AuditLogComponent implements OnInit {
  private api = inject(ApiService);
  entries = signal<AuditEntry[]>([]);
  currentPage = signal(1);
  currentFilter = signal('');

  readonly actionTypes = [
    'file.uploaded', 'rule.created', 'rule.updated', 'rule.deleted',
    'job.started', 'job.completed', 'job.failed', 'job.canceled',
    'export.downloaded', 'template.applied', 'apikey.created', 'apikey.revoked',
  ];

  ngOnInit(): void {
    this.loadEntries();
  }

  filterAction(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.currentFilter.set(value);
    this.currentPage.set(1);
    this.loadEntries();
  }

  changePage(delta: number): void {
    this.currentPage.update(p => p + delta);
    this.loadEntries();
  }

  getActionBadgeClass(action: string): string {
    if (action.includes('created') || action.includes('completed')) return 'bg-success bg-opacity-10 text-success';
    if (action.includes('deleted') || action.includes('failed') || action.includes('revoked')) return 'bg-danger bg-opacity-10 text-danger';
    if (action.includes('canceled')) return 'bg-warning bg-opacity-10 text-warning';
    return 'bg-primary bg-opacity-10 text-primary';
  }

  private loadEntries(): void {
    const params: Record<string, string | number> = { page: this.currentPage(), pageSize: 50 };
    if (this.currentFilter()) params['action'] = this.currentFilter();

    this.api.get<{ items: AuditEntry[] }>('audit', params).subscribe({
      next: (res: { items: AuditEntry[] }) => this.entries.set(res.items),
    });
  }
}
