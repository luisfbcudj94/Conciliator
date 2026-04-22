import { Component, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { ApiService } from '../../core/services/api.service';
import { ReconciliationJob } from '../../core/models/api-response.model';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, StatusBadgeComponent],
  template: `
    <div class="container-fluid">
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">Dashboard</h4>
          <p class="text-muted mb-0">Overview of your reconciliation jobs</p>
        </div>
        <a routerLink="/app/upload" class="btn btn-primary">
          <i class="bi bi-plus-lg me-1"></i> New Reconciliation
        </a>
      </div>

      <!-- Stats Cards -->
      <div class="row g-3 mb-4">
        <div class="col-md-3">
          <div class="card-stat">
            <small class="text-muted d-block mb-1">Total Jobs</small>
            <span class="fs-3 fw-bold">{{ jobs().length }}</span>
          </div>
        </div>
        <div class="col-md-3">
          <div class="card-stat">
            <small class="text-muted d-block mb-1">Completed</small>
            <span class="fs-3 fw-bold text-success">{{ completedCount() }}</span>
          </div>
        </div>
        <div class="col-md-3">
          <div class="card-stat">
            <small class="text-muted d-block mb-1">Processing</small>
            <span class="fs-3 fw-bold text-primary">{{ processingCount() }}</span>
          </div>
        </div>
        <div class="col-md-3">
          <div class="card-stat">
            <small class="text-muted d-block mb-1">Failed</small>
            <span class="fs-3 fw-bold text-danger">{{ failedCount() }}</span>
          </div>
        </div>
      </div>

      <!-- Recent Jobs Table -->
      <div class="card border-0 shadow-sm">
        <div class="card-header bg-white border-bottom-0 py-3">
          <h6 class="mb-0 fw-semibold">Recent Jobs</h6>
        </div>
        <div class="card-body p-0">
          @if (jobs().length === 0) {
            <div class="text-center py-5 text-muted">
              <i class="bi bi-inbox fs-1 d-block mb-2"></i>
              <p>No reconciliation jobs yet</p>
              <a routerLink="/app/upload" class="btn btn-sm btn-outline-primary">Start your first reconciliation</a>
            </div>
          } @else {
            <div class="table-responsive">
              <table class="table table-hover mb-0">
                <thead class="table-light">
                  <tr>
                    <th>Source File</th>
                    <th>Target File</th>
                    <th>Status</th>
                    <th>Matched</th>
                    <th>Unmatched</th>
                    <th>Progress</th>
                    <th>Created</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (job of jobs(); track job.id) {
                    <tr>
                      <td class="fw-medium">{{ job.sourceFileName }}</td>
                      <td class="fw-medium">{{ job.targetFileName }}</td>
                      <td><app-status-badge [status]="job.state" /></td>
                      <td class="text-success">{{ job.matchedCount }}</td>
                      <td class="text-danger">{{ job.unmatchedCount }}</td>
                      <td>
                        <div class="progress" style="height: 6px; width: 80px;">
                          <div class="progress-bar" [style.width.%]="job.progress || 0"></div>
                        </div>
                      </td>
                      <td class="text-muted">{{ formatDate(job.createdAt) }}</td>
                      <td>
                        <a [routerLink]="['/app/reconciliation', job.id]" class="btn btn-sm btn-outline-primary">
                          View
                        </a>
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
export class DashboardComponent implements OnInit {
  jobs = signal<ReconciliationJob[]>([]);

  constructor(private api: ApiService) {}

  ngOnInit(): void {
    this.api.get<ReconciliationJob[]>('reconciliation/jobs').subscribe({
      next: (data) => this.jobs.set(data),
      error: () => this.jobs.set([]),
    });
  }

  completedCount = () => this.jobs().filter(j => j.state === 'Completed').length;
  processingCount = () => this.jobs().filter(j => j.state === 'Processing' || j.state === 'Queued').length;
  failedCount = () => this.jobs().filter(j => j.state === 'Failed').length;

  formatDate(dateStr: string): string {
    return new Date(dateStr).toLocaleDateString();
  }
}
