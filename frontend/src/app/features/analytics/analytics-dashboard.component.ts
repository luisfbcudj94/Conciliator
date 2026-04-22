import { Component, OnInit, signal, ChangeDetectionStrategy, inject } from '@angular/core';
import { DecimalPipe, DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/services/api.service';

interface DashboardStats {
  period: string;
  jobsThisMonth: number;
  totalJobsAllTime: number;
  rowsProcessedThisMonth: number;
  matchRateThisMonth: number;
  matchedThisMonth: number;
  unmatchedThisMonth: number;
  partialThisMonth: number;
  recentJobs: { id: string; sourceFileName: string; targetFileName: string; state: string; matchRate: number; completedAt?: string }[];
}

interface TrendReport {
  summary: { totalJobs: number; averageMatchRate: number; latestMatchRate: number; matchRateTrend: number; trendDirection: string; totalRowsProcessed: number; };
  monthlyAggregates: { period: string; jobCount: number; averageMatchRate: number; totalRowsProcessed: number; totalUnmatched: number; }[];
}

@Component({
  selector: 'app-analytics-dashboard',
  standalone: true,
  imports: [DecimalPipe, DatePipe, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="container-fluid">
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">Analytics Dashboard</h4>
          <p class="text-muted mb-0">Your reconciliation performance at a glance</p>
        </div>
      </div>

      <!-- KPI Cards -->
      @if (stats(); as s) {
        <div class="row g-3 mb-4">
          <div class="col-md-3">
            <div class="card border-0 shadow-sm h-100">
              <div class="card-body text-center">
                <div class="text-muted small mb-1">Jobs This Month</div>
                <div class="fs-2 fw-bold text-primary">{{ s.jobsThisMonth }}</div>
                <div class="text-muted small">{{ s.totalJobsAllTime }} all time</div>
              </div>
            </div>
          </div>
          <div class="col-md-3">
            <div class="card border-0 shadow-sm h-100">
              <div class="card-body text-center">
                <div class="text-muted small mb-1">Match Rate</div>
                <div class="fs-2 fw-bold" [class.text-success]="s.matchRateThisMonth >= 90"
                     [class.text-warning]="s.matchRateThisMonth >= 70 && s.matchRateThisMonth < 90"
                     [class.text-danger]="s.matchRateThisMonth < 70">
                  {{ s.matchRateThisMonth }}%
                </div>
                @if (trends()?.summary; as t) {
                  <div class="small" [class.text-success]="t.matchRateTrend > 0" [class.text-danger]="t.matchRateTrend < 0">
                    <i class="bi" [class.bi-arrow-up]="t.matchRateTrend > 0" [class.bi-arrow-down]="t.matchRateTrend < 0" [class.bi-dash]="t.matchRateTrend === 0"></i>
                    {{ t.matchRateTrend > 0 ? '+' : '' }}{{ t.matchRateTrend | number:'1.1-1' }}% vs previous
                  </div>
                }
              </div>
            </div>
          </div>
          <div class="col-md-3">
            <div class="card border-0 shadow-sm h-100">
              <div class="card-body text-center">
                <div class="text-muted small mb-1">Rows Processed</div>
                <div class="fs-2 fw-bold">{{ s.rowsProcessedThisMonth | number }}</div>
                <div class="text-muted small">this month</div>
              </div>
            </div>
          </div>
          <div class="col-md-3">
            <div class="card border-0 shadow-sm h-100">
              <div class="card-body text-center">
                <div class="text-muted small mb-1">Unmatched Records</div>
                <div class="fs-2 fw-bold text-danger">{{ s.unmatchedThisMonth | number }}</div>
                <div class="text-muted small">requiring attention</div>
              </div>
            </div>
          </div>
        </div>
      }

      <div class="row g-4">
        <!-- Monthly Trend Chart (visual bars) -->
        <div class="col-md-8">
          <div class="card border-0 shadow-sm">
            <div class="card-header bg-white py-3">
              <h6 class="fw-semibold mb-0"><i class="bi bi-graph-up me-2"></i>Match Rate Trend</h6>
            </div>
            <div class="card-body">
              @if (trends()?.monthlyAggregates?.length) {
                <div class="d-flex align-items-end gap-2" style="height: 200px;">
                  @for (month of trends()!.monthlyAggregates; track month.period) {
                    <div class="flex-fill text-center">
                      <div class="position-relative" style="height: 160px;">
                        <div class="position-absolute bottom-0 w-100 rounded-top"
                             [class.bg-success]="month.averageMatchRate >= 90"
                             [class.bg-warning]="month.averageMatchRate >= 70 && month.averageMatchRate < 90"
                             [class.bg-danger]="month.averageMatchRate < 70"
                             [style.height.%]="month.averageMatchRate"
                             [title]="month.averageMatchRate + '% — ' + month.jobCount + ' jobs'">
                        </div>
                      </div>
                      <div class="small text-muted mt-1">{{ month.period.substring(5) }}</div>
                      <div class="small fw-bold">{{ month.averageMatchRate }}%</div>
                    </div>
                  }
                </div>
              } @else {
                <div class="text-center text-muted py-5">
                  <i class="bi bi-bar-chart fs-1 d-block mb-2"></i>
                  <p>No data yet. Run your first reconciliation to see trends.</p>
                </div>
              }
            </div>
          </div>
        </div>

        <!-- Recent Jobs -->
        <div class="col-md-4">
          <div class="card border-0 shadow-sm">
            <div class="card-header bg-white py-3">
              <h6 class="fw-semibold mb-0"><i class="bi bi-clock-history me-2"></i>Recent Jobs</h6>
            </div>
            <div class="card-body p-0">
              @if (stats()?.recentJobs?.length) {
                @for (job of stats()!.recentJobs; track job.id) {
                  <a [routerLink]="['/app/reconciliation', job.id]"
                     class="d-block px-3 py-2 border-bottom text-decoration-none text-dark">
                    <div class="d-flex justify-content-between">
                      <span class="small fw-medium text-truncate" style="max-width: 140px;">{{ job.sourceFileName }}</span>
                      <span class="badge" [class.bg-success]="job.state === 'Completed'"
                            [class.bg-warning]="job.state === 'Processing'"
                            [class.bg-danger]="job.state === 'Failed'">
                        {{ job.matchRate }}%
                      </span>
                    </div>
                    @if (job.completedAt) {
                      <div class="text-muted" style="font-size: 0.7rem;">{{ job.completedAt | date:'short' }}</div>
                    }
                  </a>
                }
              } @else {
                <div class="text-center text-muted py-4">
                  <p class="small">No jobs yet</p>
                </div>
              }
            </div>
          </div>
        </div>
      </div>
    </div>
  `,
})
export class AnalyticsDashboardComponent implements OnInit {
  private api = inject(ApiService);

  stats = signal<DashboardStats | null>(null);
  trends = signal<TrendReport | null>(null);

  ngOnInit(): void {
    this.api.get<DashboardStats>('analytics/dashboard').subscribe({
      next: (s: DashboardStats) => this.stats.set(s),
    });
    this.api.get<TrendReport>('analytics/trends').subscribe({
      next: (t: TrendReport) => this.trends.set(t),
    });
  }
}
