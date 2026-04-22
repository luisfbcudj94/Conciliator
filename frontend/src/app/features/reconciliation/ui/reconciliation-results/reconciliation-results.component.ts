import { Component, OnInit, OnDestroy, signal, input, computed } from '@angular/core';
import { DecimalPipe, KeyValuePipe } from '@angular/common';
import { Subscription } from 'rxjs';
import { ApiService } from '../../../../core/services/api.service';
import { PollingService, JobStatus } from '../../../../core/services/polling.service';
import { MatchResult, PaginatedResult, FieldMatch } from '../../../../core/models/api-response.model';
import { StatusBadgeComponent } from '../../../../shared/components/status-badge/status-badge.component';

interface FieldSummary {
  fieldName: string;
  matchCount: number;
  mismatchCount: number;
  matchRate: number;
}

@Component({
  selector: 'app-reconciliation-results',
  standalone: true,
  imports: [StatusBadgeComponent, DecimalPipe, KeyValuePipe],
  template: `
    <div class="container-fluid">
      <!-- Header -->
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">Reconciliation Results</h4>
          <p class="text-muted mb-0">Job: {{ jobId() }}</p>
        </div>
        <div class="d-flex align-items-center gap-2">
          @if (status()?.state === 'Completed') {
            <div class="dropdown">
              <button class="btn btn-outline-primary btn-sm dropdown-toggle" type="button" data-bs-toggle="dropdown">
                <i class="bi bi-download me-1"></i> Export
              </button>
              <ul class="dropdown-menu dropdown-menu-end">
                <li><a class="dropdown-item" (click)="exportCsv()"><i class="bi bi-filetype-csv me-2"></i>All Records (CSV)</a></li>
                <li><a class="dropdown-item" (click)="exportCsv('Exact')"><i class="bi bi-check-circle me-2 text-success"></i>Exact Matches</a></li>
                <li><a class="dropdown-item" (click)="exportCsv('Partial')"><i class="bi bi-exclamation-circle me-2 text-warning"></i>Partial Matches</a></li>
                <li><a class="dropdown-item" (click)="exportCsv('Unmatched')"><i class="bi bi-x-circle me-2 text-danger"></i>Unmatched Records</a></li>
              </ul>
            </div>
          }
          @if (status(); as s) {
            <app-status-badge [status]="s.state" />
          }
        </div>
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
                <small class="text-muted d-block mb-1">Exact Match</small>
                <span class="fs-3 fw-bold text-success">{{ s.matchedCount | number }}</span>
              </div>
            </div>
            <div class="col-md-3">
              <div class="card-stat bg-partial">
                <small class="text-muted d-block mb-1">Partial (Fields Differ)</small>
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
                <div class="progress-bar bg-success" [style.width.%]="exactRate()"></div>
                <div class="progress-bar bg-warning" [style.width.%]="partialRate()"></div>
              </div>
              <div class="d-flex gap-3 mt-2">
                <small class="text-muted"><span class="badge bg-success">&nbsp;</span> Exact {{ exactRate() | number:'1.1-1' }}%</small>
                <small class="text-muted"><span class="badge bg-warning">&nbsp;</span> Partial {{ partialRate() | number:'1.1-1' }}%</small>
                <small class="text-muted"><span class="badge bg-danger">&nbsp;</span> Unmatched {{ unmatchedRate() | number:'1.1-1' }}%</small>
              </div>
            </div>
          </div>

          <!-- Field-Level Summary -->
          @if (fieldSummaries().length > 0) {
            <div class="card border-0 shadow-sm mb-4">
              <div class="card-header bg-white py-3">
                <h6 class="fw-semibold mb-0"><i class="bi bi-bar-chart me-1"></i> Field-Level Match Rates</h6>
              </div>
              <div class="card-body p-0">
                <table class="table table-sm mb-0">
                  <thead class="table-light">
                    <tr>
                      <th>Field</th>
                      <th class="text-end">Match</th>
                      <th class="text-end">Mismatch</th>
                      <th class="text-end">Match Rate</th>
                      <th style="width: 30%"></th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (fs of fieldSummaries(); track fs.fieldName) {
                      <tr>
                        <td class="fw-medium">{{ fs.fieldName }}</td>
                        <td class="text-end text-success">{{ fs.matchCount | number }}</td>
                        <td class="text-end text-danger">{{ fs.mismatchCount | number }}</td>
                        <td class="text-end fw-bold">{{ fs.matchRate | number:'1.1-1' }}%</td>
                        <td>
                          <div class="progress" style="height: 6px;">
                            <div class="progress-bar bg-success" [style.width.%]="fs.matchRate"></div>
                          </div>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            </div>
          }
        }
      }

      <!-- Results Filter Tabs + Table -->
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
                  <i class="bi bi-check-circle text-success me-1"></i> Exact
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
                      <th style="width: 30px;"></th>
                      <th>Status</th>
                      <th>Score</th>
                      <th>Source Record</th>
                      <th>Target Record</th>
                      <th>Field Matches</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (match of matches(); track match.id) {
                      <!-- Main Row -->
                      <tr
                        class="cursor-pointer"
                        [class.bg-match]="match.status === 'Exact'"
                        [class.bg-partial]="match.status === 'Partial'"
                        [class.bg-mismatch]="match.status === 'Unmatched'"
                        (click)="toggleExpand(match.id)"
                      >
                        <td class="text-center">
                          <i class="bi" [class.bi-chevron-down]="expandedId() === match.id" [class.bi-chevron-right]="expandedId() !== match.id"></i>
                        </td>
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

                      <!-- Expandable Detail Row -->
                      @if (expandedId() === match.id) {
                        <tr class="bg-light">
                          <td colspan="6" class="p-0">
                            <div class="p-3">
                              <h6 class="fw-semibold mb-2 small">Side-by-Side Field Comparison</h6>
                              <table class="table table-sm table-bordered mb-0 bg-white">
                                <thead class="table-light">
                                  <tr>
                                    <th>Field</th>
                                    <th>Source Value</th>
                                    <th>Target Value</th>
                                    <th class="text-center" style="width: 80px;">Status</th>
                                  </tr>
                                </thead>
                                <tbody>
                                  @for (row of getDetailRows(match); track row.field) {
                                    <tr [class.table-danger]="row.status === 'mismatch'" [class.table-warning]="row.status === 'missing'">
                                      <td class="fw-medium">{{ row.field }}</td>
                                      <td>{{ row.sourceValue ?? '—' }}</td>
                                      <td>{{ row.targetValue ?? '—' }}</td>
                                      <td class="text-center">
                                        @if (row.status === 'match') {
                                          <i class="bi bi-check-circle-fill text-success"></i>
                                        } @else if (row.status === 'mismatch') {
                                          <i class="bi bi-x-circle-fill text-danger"></i>
                                        } @else {
                                          <i class="bi bi-dash-circle text-muted"></i>
                                        }
                                      </td>
                                    </tr>
                                  }
                                </tbody>
                              </table>
                            </div>
                          </td>
                        </tr>
                      }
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
  styles: [`
    .cursor-pointer { cursor: pointer; }
  `],
})
export class ReconciliationResultsComponent implements OnInit, OnDestroy {
  jobId = input.required<string>();

  status = signal<JobStatus & { matchedCount?: number; unmatchedCount?: number; partialMatchCount?: number } | null>(null);
  matches = signal<MatchResult[]>([]);
  activeTab = signal('all');
  currentPage = signal(1);
  totalCount = signal(0);
  expandedId = signal<string | null>(null);
  fieldSummaries = signal<FieldSummary[]>([]);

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
    const s = this.status() as any;
    return ((s?.matchedCount || 0) + (s?.partialMatchCount || 0)) / total * 100;
  }

  exactRate(): number {
    const total = this.totalRecords();
    return total === 0 ? 0 : ((this.status() as any)?.matchedCount || 0) / total * 100;
  }

  partialRate(): number {
    const total = this.totalRecords();
    return total === 0 ? 0 : ((this.status() as any)?.partialMatchCount || 0) / total * 100;
  }

  unmatchedRate(): number {
    const total = this.totalRecords();
    return total === 0 ? 0 : ((this.status() as any)?.unmatchedCount || 0) / total * 100;
  }

  loadMatches(filter: string): void {
    this.activeTab.set(filter);
    this.currentPage.set(1);
    this.expandedId.set(null);
    this.fetchMatches();
  }

  changePage(delta: number): void {
    this.currentPage.update(p => p + delta);
    this.expandedId.set(null);
    this.fetchMatches();
  }

  toggleExpand(matchId: string): void {
    this.expandedId.set(this.expandedId() === matchId ? null : matchId);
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
        this.computeFieldSummaries(result.items);
      },
    });
  }

  private computeFieldSummaries(items: MatchResult[]): void {
    if (this.fieldSummaries().length > 0) return; // Only compute once

    const fieldStats = new Map<string, { match: number; mismatch: number }>();
    for (const item of items) {
      for (const fm of item.fieldMatches) {
        const stats = fieldStats.get(fm.fieldName) ?? { match: 0, mismatch: 0 };
        if (fm.isMatch) stats.match++; else stats.mismatch++;
        fieldStats.set(fm.fieldName, stats);
      }
    }

    const summaries: FieldSummary[] = [];
    for (const [fieldName, stats] of fieldStats) {
      const total = stats.match + stats.mismatch;
      summaries.push({
        fieldName,
        matchCount: stats.match,
        mismatchCount: stats.mismatch,
        matchRate: total > 0 ? (stats.match / total) * 100 : 0,
      });
    }
    this.fieldSummaries.set(summaries);
  }

  getDetailRows(match: MatchResult): { field: string; sourceValue: unknown; targetValue: unknown; status: 'match' | 'mismatch' | 'missing' }[] {
    const rows: { field: string; sourceValue: unknown; targetValue: unknown; status: 'match' | 'mismatch' | 'missing' }[] = [];
    const fieldMatchMap = new Map<string, FieldMatch>();
    for (const fm of match.fieldMatches) {
      fieldMatchMap.set(fm.fieldName, fm);
    }

    // First: show field matches from rules
    for (const fm of match.fieldMatches) {
      rows.push({
        field: fm.fieldName,
        sourceValue: fm.sourceValue,
        targetValue: fm.targetValue,
        status: fm.isMatch ? 'match' : 'mismatch',
      });
    }

    // Then: show remaining source fields not covered by rules
    const covered = new Set(match.fieldMatches.map(fm => fm.fieldName));
    if (match.sourceRecord) {
      for (const [key, val] of Object.entries(match.sourceRecord)) {
        if (covered.has(key)) continue;
        const targetVal = match.targetRecord?.[key];
        const valStr = String(val ?? '');
        const targetStr = String(targetVal ?? '');
        rows.push({
          field: key,
          sourceValue: val,
          targetValue: targetVal ?? null,
          status: match.targetRecord ? (valStr === targetStr ? 'match' : 'mismatch') : 'missing',
        });
      }
    }

    return rows;
  }

  summarizeRecord(record: Record<string, unknown>): string {
    const entries = Object.entries(record).slice(0, 3);
    return entries.map(([k, v]) => `${k}: ${v}`).join(' | ');
  }

  exportCsv(status?: string): void {
    const params = new URLSearchParams();
    params.set('format', 'csv');
    if (status) params.set('status', status);

    const url = `${this.api['baseUrl']}/reconciliation/${this.jobId()}/export?${params.toString()}`;
    const a = document.createElement('a');
    a.href = url;
    a.download = '';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
  }
}
