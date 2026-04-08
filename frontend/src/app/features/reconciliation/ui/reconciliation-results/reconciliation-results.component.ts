import { Component, OnInit, OnDestroy, signal, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Subscription } from 'rxjs';
import { ApiService } from '../../../../core/services/api.service';
import { PollingService, JobStatus } from '../../../../core/services/polling.service';
import { MatchResult, PaginatedResult } from '../../../../core/models/api-response.model';
import { StatusBadgeComponent } from '../../../../shared/components/status-badge/status-badge.component';

@Component({
  selector: 'app-reconciliation-results',
  standalone: true,
  imports: [StatusBadgeComponent, DecimalPipe],
  template: `
    <div class="container-fluid">
      <!-- Header -->
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">Reconciliation Results</h4>
          <p class="text-muted mb-0">Job: {{ jobId() }}</p>
        </div>
        @if (status(); as s) {
          <app-status-badge [status]="s.state" />
        }
      </div>

      <!-- Progress Bar (while processing) -->
      @if (status(); as s) {
        @if (s.state === 'Processing' || s.state === 'Queued') {
          <div class="card border-0 shadow-sm mb-4">
            <div class="card-body">
              <div class="d-flex justify-content-between mb-2">
                <span class="fw-medium">Processing...</span>
                <span class="text-muted">{{ s.processedChunks }} / {{ s.totalChunks }} chunks</span>
              </div>
              <div class="progress" style="height: 12px;">
                <div
                  class="progress-bar progress-bar-striped progress-bar-animated"
                  [style.width.%]="s.progress"
                ></div>
              </div>
            </div>
          </div>
        }
      }

      <!-- Summary Cards -->
      @if (status(); as s) {
        @if (s.state === 'Completed') {
          <div class="row g-3 mb-4">
            <div class="col-md-3">
              <div class="card-stat">
                <small class="text-muted d-block mb-1">Total Records</small>
                <span class="fs-3 fw-bold">{{ totalRecords() | number }}</span>
              </div>
            </div>
            <div class="col-md-3">
              <div class="card-stat bg-match">
                <small class="text-muted d-block mb-1">Matched</small>
                <span class="fs-3 fw-bold text-success">{{ s.matchedCount | number }}</span>
              </div>
            </div>
            <div class="col-md-3">
              <div class="card-stat bg-partial">
                <small class="text-muted d-block mb-1">Partial Match</small>
                <span class="fs-3 fw-bold text-warning">{{ s.partialMatchCount | number }}</span>
              </div>
            </div>
            <div class="col-md-3">
              <div class="card-stat bg-mismatch">
                <small class="text-muted d-block mb-1">Unmatched</small>
                <span class="fs-3 fw-bold text-danger">{{ s.unmatchedCount | number }}</span>
              </div>
            </div>
          </div>

          <!-- Match Rate Bar -->
          <div class="card border-0 shadow-sm mb-4">
            <div class="card-body">
              <div class="d-flex justify-content-between mb-2">
                <span class="fw-semibold">Match Rate</span>
                <span class="fw-bold">{{ matchRate() | number:'1.1-1' }}%</span>
              </div>
              <div class="progress" style="height: 8px;">
                <div class="progress-bar bg-success" [style.width.%]="matchRate()"></div>
              </div>
            </div>
          </div>
        }
      }

      <!-- Results Filter Tabs -->
      @if (status()?.state === 'Completed') {
        <div class="card border-0 shadow-sm">
          <div class="card-header bg-white border-bottom-0 py-3">
            <ul class="nav nav-pills nav-sm">
              <li class="nav-item">
                <button class="nav-link" [class.active]="activeTab() === 'all'" (click)="loadMatches('all')">
                  All
                </button>
              </li>
              <li class="nav-item">
                <button class="nav-link" [class.active]="activeTab() === 'Exact'" (click)="loadMatches('Exact')">
                  <i class="bi bi-check-circle text-success me-1"></i> Matched
                </button>
              </li>
              <li class="nav-item">
                <button class="nav-link" [class.active]="activeTab() === 'Partial'" (click)="loadMatches('Partial')">
                  <i class="bi bi-exclamation-circle text-warning me-1"></i> Partial
                </button>
              </li>
              <li class="nav-item">
                <button class="nav-link" [class.active]="activeTab() === 'Unmatched'" (click)="loadMatches('Unmatched')">
                  <i class="bi bi-x-circle text-danger me-1"></i> Unmatched
                </button>
              </li>
            </ul>
          </div>
          <div class="card-body p-0">
            @if (matches().length === 0) {
              <div class="text-center py-5 text-muted">
                <p>No records found for this filter</p>
              </div>
            } @else {
              <div class="table-responsive">
                <table class="table table-hover table-sm mb-0">
                  <thead class="table-light">
                    <tr>
                      <th>Status</th>
                      <th>Score</th>
                      <th>Source Record</th>
                      <th>Target Record</th>
                      <th>Field Matches</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (match of matches(); track match.id) {
                      <tr
                        [class.bg-match]="match.status === 'Exact'"
                        [class.bg-partial]="match.status === 'Partial'"
                        [class.bg-mismatch]="match.status === 'Unmatched'"
                      >
                        <td><app-status-badge [status]="match.status" /></td>
                        <td>
                          <span class="fw-medium">{{ (match.score * 100) | number:'1.0-0' }}%</span>
                        </td>
                        <td>
                          <small class="text-break">
                            {{ summarizeRecord(match.sourceRecord) }}
                          </small>
                        </td>
                        <td>
                          <small class="text-break">
                            {{ match.targetRecord ? summarizeRecord(match.targetRecord) : '—' }}
                          </small>
                        </td>
                        <td>
                          @for (fm of match.fieldMatches; track fm.fieldName) {
                            <span
                              class="badge me-1"
                              [class.bg-success]="fm.isMatch"
                              [class.bg-danger]="!fm.isMatch"
                            >
                              {{ fm.fieldName }}
                            </span>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>

              <!-- Pagination -->
              <div class="d-flex justify-content-between align-items-center p-3 border-top">
                <small class="text-muted">
                  Showing {{ matches().length }} of {{ totalCount() }} records
                </small>
                <div class="btn-group btn-group-sm">
                  <button class="btn btn-outline-secondary" [disabled]="currentPage() <= 1" (click)="changePage(-1)">
                    <i class="bi bi-chevron-left"></i>
                  </button>
                  <button class="btn btn-outline-secondary" disabled>Page {{ currentPage() }}</button>
                  <button class="btn btn-outline-secondary" [disabled]="matches().length < 50" (click)="changePage(1)">
                    <i class="bi bi-chevron-right"></i>
                  </button>
                </div>
              </div>
            }
          </div>
        </div>
      }

      <!-- Error State -->
      @if (status()?.state === 'Failed') {
        <div class="alert alert-danger">
          <i class="bi bi-exclamation-triangle me-2"></i>
          <strong>Reconciliation failed:</strong> {{ status()?.error || 'Unknown error' }}
        </div>
      }
    </div>
  `,
})
export class ReconciliationResultsComponent implements OnInit, OnDestroy {
  jobId = input.required<string>();

  status = signal<JobStatus & { matchedCount?: number; unmatchedCount?: number; partialMatchCount?: number } | null>(null);
  matches = signal<MatchResult[]>([]);
  activeTab = signal('all');
  currentPage = signal(1);
  totalCount = signal(0);

  private pollSub?: Subscription;

  constructor(private api: ApiService, private polling: PollingService) {}

  ngOnInit(): void {
    this.pollSub = this.polling.pollJobStatus(this.jobId()).subscribe({
      next: (status: any) => {
        this.status.set(status);
        if (status.state === 'Completed') {
          this.loadMatches('all');
        }
      },
    });
  }

  ngOnDestroy(): void {
    this.pollSub?.unsubscribe();
  }

  totalRecords(): number {
    const s = this.status() as any;
    return (s?.matchedCount || 0) + (s?.unmatchedCount || 0) + (s?.partialMatchCount || 0);
  }

  matchRate(): number {
    const total = this.totalRecords();
    if (total === 0) return 0;
    const matched = (this.status() as any)?.matchedCount || 0;
    return (matched / total) * 100;
  }

  loadMatches(filter: string): void {
    this.activeTab.set(filter);
    this.currentPage.set(1);
    this.fetchMatches();
  }

  changePage(delta: number): void {
    this.currentPage.update(p => p + delta);
    this.fetchMatches();
  }

  private fetchMatches(): void {
    const statusFilter = this.activeTab() === 'all' ? undefined : this.activeTab();
    const params: Record<string, string | number> = {
      page: this.currentPage(),
      pageSize: 50,
    };
    if (statusFilter) {
      params['status'] = statusFilter;
    }

    this.api.get<PaginatedResult<MatchResult>>(`reconciliation/${this.jobId()}/matches`, params).subscribe({
      next: (result) => {
        this.matches.set(result.items);
        this.totalCount.set(result.totalCount);
      },
    });
  }

  summarizeRecord(record: Record<string, unknown>): string {
    const entries = Object.entries(record).slice(0, 3);
    return entries.map(([k, v]) => `${k}: ${v}`).join(' | ');
  }
}
