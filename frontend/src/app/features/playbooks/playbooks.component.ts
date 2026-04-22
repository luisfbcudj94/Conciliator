import { Component, OnInit, signal, ChangeDetectionStrategy, inject } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/services/api.service';

interface PlaybookInfo {
  id: string;
  name: string;
  description?: string;
  ruleIds: string[];
  columnMappings: { sourceColumn: string; targetColumn: string; purpose: string }[];
  usageCount: number;
  lastUsedAt?: string;
  createdBy: string;
  createdAt: string;
}

@Component({
  selector: 'app-playbooks',
  standalone: true,
  imports: [DatePipe, DecimalPipe, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="container-fluid">
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">Playbooks</h4>
          <p class="text-muted mb-0">Reusable reconciliation configurations — one-click repeat runs</p>
        </div>
        <a routerLink="/app/reconciliation" class="btn btn-primary btn-sm">
          <i class="bi bi-play-circle me-1"></i> New Reconciliation
        </a>
      </div>

      @if (playbooks().length === 0) {
        <div class="card border-0 shadow-sm">
          <div class="card-body text-center py-5">
            <i class="bi bi-journal-bookmark fs-1 text-muted d-block mb-3"></i>
            <h5>No Playbooks Yet</h5>
            <p class="text-muted">Playbooks are created automatically when you run a reconciliation.<br>
            They save your column mappings and rules for easy re-use.</p>
          </div>
        </div>
      } @else {
        <div class="row g-3">
          @for (pb of playbooks(); track pb.id) {
            <div class="col-md-6 col-lg-4">
              <div class="card border-0 shadow-sm h-100">
                <div class="card-body">
                  <div class="d-flex justify-content-between align-items-start mb-2">
                    <h6 class="fw-bold mb-0">{{ pb.name }}</h6>
                    <span class="badge bg-primary bg-opacity-10 text-primary">{{ pb.usageCount }} runs</span>
                  </div>
                  @if (pb.description) {
                    <p class="small text-muted mb-2">{{ pb.description }}</p>
                  }
                  <div class="small mb-2">
                    <span class="text-muted">{{ pb.columnMappings.length }} mappings</span>
                    <span class="mx-1">·</span>
                    <span class="text-muted">{{ pb.ruleIds.length }} rules</span>
                  </div>
                  @if (pb.lastUsedAt) {
                    <div class="small text-muted">Last used: {{ pb.lastUsedAt | date:'short' }}</div>
                  }
                </div>
                <div class="card-footer bg-transparent border-top-0 d-flex gap-2">
                  <button class="btn btn-sm btn-outline-primary flex-grow-1">
                    <i class="bi bi-play me-1"></i> Run
                  </button>
                  <button class="btn btn-sm btn-outline-danger" (click)="deletePlaybook(pb.id)">
                    <i class="bi bi-trash"></i>
                  </button>
                </div>
              </div>
            </div>
          }
        </div>
      }
    </div>
  `,
})
export class PlaybooksComponent implements OnInit {
  private api = inject(ApiService);
  playbooks = signal<PlaybookInfo[]>([]);

  ngOnInit(): void {
    this.api.get<PlaybookInfo[]>('playbooks').subscribe({
      next: (data: PlaybookInfo[]) => this.playbooks.set(data),
    });
  }

  deletePlaybook(id: string): void {
    this.api.delete<void>(`playbooks/${id}`).subscribe({
      next: () => this.playbooks.update(list => list.filter((p: PlaybookInfo) => p.id !== id)),
    });
  }
}
