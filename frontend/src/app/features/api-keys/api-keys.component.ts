import { Component, OnInit, signal, ChangeDetectionStrategy, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ApiService } from '../../core/services/api.service';
import { NotificationService } from '../../core/services/notification.service';

interface ApiKeyInfo {
  id: string;
  name: string;
  keyPreview: string;
  permissions: string[];
  rateLimitPerMinute: number;
  lastUsedAt?: string;
  expiresAt?: string;
  isActive: boolean;
  createdAt: string;
}

@Component({
  selector: 'app-api-keys',
  standalone: true,
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="container-fluid">
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">API Keys</h4>
          <p class="text-muted mb-0">Manage programmatic access to Conciliator</p>
        </div>
        <button class="btn btn-primary btn-sm" (click)="showCreateForm.set(true)">
          <i class="bi bi-plus-lg me-1"></i> Create API Key
        </button>
      </div>

      <!-- Newly created key alert -->
      @if (newKeyRaw()) {
        <div class="alert alert-success d-flex align-items-start gap-3">
          <i class="bi bi-key fs-4"></i>
          <div class="flex-grow-1">
            <strong>API Key Created!</strong>
            <p class="mb-1 small">Copy this key now — it will not be shown again.</p>
            <code class="d-block bg-dark text-light p-2 rounded mb-2 user-select-all">{{ newKeyRaw() }}</code>
            <button class="btn btn-sm btn-outline-success" (click)="copyKey()">
              <i class="bi bi-clipboard me-1"></i> Copy to Clipboard
            </button>
          </div>
          <button class="btn-close" (click)="newKeyRaw.set(null)"></button>
        </div>
      }

      <!-- Create form -->
      @if (showCreateForm()) {
        <div class="card border-0 shadow-sm mb-4">
          <div class="card-body">
            <h6 class="fw-semibold mb-3">Create New API Key</h6>
            <div class="row g-3">
              <div class="col-md-6">
                <label class="form-label small">Key Name</label>
                <input type="text" class="form-control form-control-sm" placeholder="e.g., Production API"
                       #keyName>
              </div>
              <div class="col-md-6">
                <label class="form-label small">Permissions</label>
                <div class="d-flex gap-3">
                  <div class="form-check">
                    <input class="form-check-input" type="checkbox" checked id="perm-read">
                    <label class="form-check-label small" for="perm-read">Read</label>
                  </div>
                  <div class="form-check">
                    <input class="form-check-input" type="checkbox" id="perm-write">
                    <label class="form-check-label small" for="perm-write">Write</label>
                  </div>
                  <div class="form-check">
                    <input class="form-check-input" type="checkbox" id="perm-export">
                    <label class="form-check-label small" for="perm-export">Export</label>
                  </div>
                </div>
              </div>
            </div>
            <div class="mt-3 d-flex gap-2">
              <button class="btn btn-primary btn-sm" (click)="createKey(keyName.value)">Create</button>
              <button class="btn btn-outline-secondary btn-sm" (click)="showCreateForm.set(false)">Cancel</button>
            </div>
          </div>
        </div>
      }

      <!-- Keys list -->
      <div class="card border-0 shadow-sm">
        <div class="card-body p-0">
          @if (keys().length === 0) {
            <div class="text-center py-5 text-muted">
              <i class="bi bi-key fs-1 d-block mb-2"></i>
              <p>No API keys created yet</p>
            </div>
          } @else {
            <div class="table-responsive">
              <table class="table table-hover table-sm mb-0">
                <thead class="table-light">
                  <tr>
                    <th>Name</th>
                    <th>Key</th>
                    <th>Permissions</th>
                    <th>Last Used</th>
                    <th>Created</th>
                    <th>Status</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (key of keys(); track key.id) {
                    <tr [class.opacity-50]="!key.isActive">
                      <td class="fw-medium">{{ key.name }}</td>
                      <td><code class="small">{{ key.keyPreview }}</code></td>
                      <td>
                        @for (p of key.permissions; track p) {
                          <span class="badge bg-secondary me-1">{{ p }}</span>
                        }
                      </td>
                      <td class="small text-muted">{{ key.lastUsedAt ? (key.lastUsedAt | date:'short') : 'Never' }}</td>
                      <td class="small text-muted">{{ key.createdAt | date:'mediumDate' }}</td>
                      <td>
                        <span class="badge" [class.bg-success]="key.isActive" [class.bg-danger]="!key.isActive">
                          {{ key.isActive ? 'Active' : 'Revoked' }}
                        </span>
                      </td>
                      <td>
                        @if (key.isActive) {
                          <button class="btn btn-outline-danger btn-sm" (click)="revokeKey(key.id)">
                            <i class="bi bi-x-circle"></i> Revoke
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </div>
      </div>
    </div>
  `,
})
export class ApiKeysComponent implements OnInit {
  private api = inject(ApiService);
  private notifications = inject(NotificationService);

  keys = signal<ApiKeyInfo[]>([]);
  showCreateForm = signal(false);
  newKeyRaw = signal<string | null>(null);

  ngOnInit(): void {
    this.loadKeys();
  }

  createKey(name: string): void {
    if (!name.trim()) return;

    this.api.post<{ key: string }>('api-keys', { name, permissions: ['read', 'write', 'export'] }).subscribe({
      next: (res: any) => {
        this.newKeyRaw.set(res.key);
        this.showCreateForm.set(false);
        this.loadKeys();
      },
    });
  }

  revokeKey(id: string): void {
    this.api.delete<void>(`api-keys/${id}`).subscribe({
      next: () => {
        this.notifications.success('API key revoked');
        this.loadKeys();
      },
    });
  }

  copyKey(): void {
    const key = this.newKeyRaw();
    if (key) {
      navigator.clipboard.writeText(key);
      this.notifications.success('API key copied to clipboard');
    }
  }

  private loadKeys(): void {
    this.api.get<ApiKeyInfo[]>('api-keys').subscribe({
      next: (keys: ApiKeyInfo[]) => this.keys.set(keys),
    });
  }
}
