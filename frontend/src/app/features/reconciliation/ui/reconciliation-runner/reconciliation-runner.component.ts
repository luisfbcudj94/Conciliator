import { Component, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DecimalPipe } from '@angular/common';
import { ApiService } from '../../../../core/services/api.service';
import { ReconciliationJob } from '../../../../core/models/api-response.model';
import { StatusBadgeComponent } from '../../../../shared/components/status-badge/status-badge.component';

@Component({
  selector: 'app-reconciliation-runner',
  standalone: true,
  imports: [RouterLink, DecimalPipe, StatusBadgeComponent],
  template: `
    <div class="container-fluid">
      <h4 class="fw-bold mb-1">Reconciliation</h4>
      <p class="text-muted mb-4">View and manage reconciliation jobs</p>

      <div class="row g-3 mb-4">
        <div class="col-12">
          <a routerLink="/app/upload" class="btn btn-primary">
            <i class="bi bi-plus-lg me-1"></i> New Reconciliation
          </a>
        </div>
      </div>

      <div class="card border-0 shadow-sm">
        <div class="card-header bg-white border-bottom-0 py-3">
          <h6 class="mb-0 fw-semibold">All Jobs</h6>
        </div>
        <div class="card-body p-0">
          @if (jobs().length === 0) {
            <div class="text-center py-5 text-muted">
              <i class="bi bi-arrow-left-right fs-1 d-block mb-2"></i>
              <p>No reconciliation jobs found</p>
            </div>
          } @else {
            <div class="table-responsive">
              <table class="table table-hover mb-0">
                <thead class="table-light">
                  <tr>
                    <th>Source</th>
                    <th>Target</th>
                    <th>Status</th>
                    <th>Progress</th>
                    <th>Matched</th>
                    <th>Partial</th>
                    <th>Unmatched</th>
                    <th>Created</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (job of jobs(); track job.id) {
                    <tr>
                      <td class="fw-medium">{{ job.sourceFileName || 'Source' }}</td>
                      <td class="fw-medium">{{ job.targetFileName || 'Target' }}</td>
                      <td><app-status-badge [status]="job.state" /></td>
                      <td>
                        <div class="d-flex align-items-center gap-2">
                          <div class="progress flex-grow-1" style="height: 6px; min-width: 60px;">
                            <div class="progress-bar" [style.width.%]="job.progress || 0"></div>
                          </div>
                          <small class="text-muted">{{ (job.progress || 0) | number:'1.0-0' }}%</small>
                        </div>
                      </td>
                      <td class="text-success fw-medium">{{ job.matchedCount }}</td>
                      <td class="text-warning fw-medium">{{ job.partialMatchCount }}</td>
                      <td class="text-danger fw-medium">{{ job.unmatchedCount }}</td>
                      <td class="text-muted">{{ formatDate(job.createdAt) }}</td>
                      <td>
                        <a [routerLink]="['/app/reconciliation', job.id]" class="btn btn-sm btn-outline-primary">
                          <i class="bi bi-eye me-1"></i> View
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
export class ReconciliationRunnerComponent implements OnInit {
  jobs = signal<ReconciliationJob[]>([]);

  constructor(private api: ApiService) {}

  ngOnInit(): void {
    this.api.get<ReconciliationJob[]>('reconciliation/jobs').subscribe({
      next: (data) => this.jobs.set(data),
      error: () => this.jobs.set([]),
    });
  }

  formatDate(dateStr: string): string {
    return new Date(dateStr).toLocaleString();
  }
}
