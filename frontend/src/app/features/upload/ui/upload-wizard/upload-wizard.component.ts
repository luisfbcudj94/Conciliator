import { Component, signal, computed } from '@angular/core';
import { Router } from '@angular/router';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { FileDropzoneComponent } from '../../../../shared/components/file-dropzone/file-dropzone.component';
import { StepperComponent, StepConfig } from '../../../../shared/components/stepper/stepper.component';
import { FileParserService, ParsedFileData } from '../../data-access/file-parser.service';
import { ApiService } from '../../../../core/services/api.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { FileUploadResult, ColumnMapping } from '../../../../core/models/api-response.model';

@Component({
  selector: 'app-upload-wizard',
  standalone: true,
  imports: [DecimalPipe, FormsModule, FileDropzoneComponent, StepperComponent],
  template: `
    <div class="container-fluid">
      <h4 class="fw-bold mb-1">Upload Files</h4>
      <p class="text-muted mb-4">Upload your source and target files for reconciliation</p>

      <app-stepper [steps]="steps" [currentStep]="currentStep()" />

      <div class="card border-0 shadow-sm">
        <div class="card-body p-4">

          <!-- Step 1: File Selection -->
          @if (currentStep() === 0) {
            <div class="row g-4">
              <div class="col-md-6">
                <h6 class="fw-semibold mb-3">Source File</h6>
                <app-file-dropzone
                  label="Drop source file here"
                  [file]="sourceFile()"
                  (fileSelected)="onSourceFileSelected($event)"
                />
                @if (sourcePreview()) {
                  <div class="mt-2">
                    <label class="form-label text-muted small mb-1">Display Name</label>
                    <input
                      type="text"
                      class="form-control form-control-sm"
                      [ngModel]="sourceFileName()"
                      (ngModelChange)="sourceFileName.set($event)"
                      placeholder="Source name"
                    />
                    <small class="text-muted d-block mt-1">
                      <i class="bi bi-check-circle text-success me-1"></i>
                      {{ sourcePreview()!.totalRows | number }} rows, {{ sourcePreview()!.headers.length }} columns detected
                    </small>
                  </div>
                }
              </div>
              <div class="col-md-6">
                <h6 class="fw-semibold mb-3">Target File</h6>
                <app-file-dropzone
                  label="Drop target file here"
                  [file]="targetFile()"
                  (fileSelected)="onTargetFileSelected($event)"
                />
                @if (targetPreview()) {
                  <div class="mt-2">
                    <label class="form-label text-muted small mb-1">Display Name</label>
                    <input
                      type="text"
                      class="form-control form-control-sm"
                      [ngModel]="targetFileName()"
                      (ngModelChange)="targetFileName.set($event)"
                      placeholder="Target name"
                    />
                    <small class="text-muted d-block mt-1">
                      <i class="bi bi-check-circle text-success me-1"></i>
                      {{ targetPreview()!.totalRows | number }} rows, {{ targetPreview()!.headers.length }} columns detected
                    </small>
                  </div>
                }
              </div>
            </div>
          }

          <!-- Step 2: Preview & Data Types -->
          @if (currentStep() === 1) {
            <div class="row g-4">
              <div class="col-md-6">
                <h6 class="fw-semibold mb-3">{{ sourceFileName() || 'Source' }} Preview</h6>
                @if (sourcePreview(); as sp) {
                  <div class="table-responsive" style="max-height: 400px;">
                    <table class="table table-sm table-striped">
                      <thead class="table-light sticky-top">
                        <tr>
                          @for (h of sp.headers; track h) {
                            <th>
                              {{ h }}
                              <br><small class="text-muted fw-normal">{{ getColumnType(sp, h) }}</small>
                            </th>
                          }
                        </tr>
                      </thead>
                      <tbody>
                        @for (row of sp.rows.slice(0, 20); track $index) {
                          <tr>
                            @for (h of sp.headers; track h) {
                              <td class="text-truncate" style="max-width: 150px;">{{ row[h] }}</td>
                            }
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              </div>
              <div class="col-md-6">
                <h6 class="fw-semibold mb-3">{{ targetFileName() || 'Target' }} Preview</h6>
                @if (targetPreview(); as tp) {
                  <div class="table-responsive" style="max-height: 400px;">
                    <table class="table table-sm table-striped">
                      <thead class="table-light sticky-top">
                        <tr>
                          @for (h of tp.headers; track h) {
                            <th>
                              {{ h }}
                              <br><small class="text-muted fw-normal">{{ getColumnType(tp, h) }}</small>
                            </th>
                          }
                        </tr>
                      </thead>
                      <tbody>
                        @for (row of tp.rows.slice(0, 20); track $index) {
                          <tr>
                            @for (h of tp.headers; track h) {
                              <td class="text-truncate" style="max-width: 150px;">{{ row[h] }}</td>
                            }
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              </div>
            </div>
          }

          <!-- Step 3: Column Mapping (Key + Compare) -->
          @if (currentStep() === 2) {
            <!-- Key Fields Section -->
            <div class="mb-4">
              <h6 class="fw-semibold mb-1"><i class="bi bi-key me-1"></i> Key Fields</h6>
              <p class="text-muted mb-3 small">Match records by these columns (at least 1 required). Records are joined when ALL key fields match.</p>

              @for (mapping of keyMappings(); track $index; let i = $index) {
                <div class="row g-2 mb-2 align-items-center">
                  <div class="col-md-5">
                    <select class="form-select" [(ngModel)]="mapping.sourceColumn" (ngModelChange)="triggerUpdate()">
                      <option value="">-- {{ sourceFileName() || 'Source' }} Column --</option>
                      @for (h of sourcePreview()?.headers || []; track h) {
                        <option [value]="h">{{ h }}</option>
                      }
                    </select>
                  </div>
                  <div class="col-md-1 text-center">
                    <i class="bi bi-arrow-right text-muted"></i>
                  </div>
                  <div class="col-md-5">
                    <select class="form-select" [(ngModel)]="mapping.targetColumn" (ngModelChange)="triggerUpdate()">
                      <option value="">-- {{ targetFileName() || 'Target' }} Column --</option>
                      @for (h of targetPreview()?.headers || []; track h) {
                        <option [value]="h">{{ h }}</option>
                      }
                    </select>
                  </div>
                  <div class="col-md-1">
                    @if (keyMappings().length > 1) {
                      <button class="btn btn-sm btn-outline-danger" (click)="removeKeyMapping(i)">
                        <i class="bi bi-trash"></i>
                      </button>
                    }
                  </div>
                </div>
              }

              <button class="btn btn-sm btn-outline-primary mt-1" (click)="addKeyMapping()">
                <i class="bi bi-plus me-1"></i> Add Key Field
              </button>
            </div>

            <!-- Compare Fields Section -->
            <div>
              <h6 class="fw-semibold mb-1"><i class="bi bi-bar-chart me-1"></i> Comparison Fields</h6>
              <p class="text-muted mb-3 small">Compare these after matching to detect differences (optional). Mismatches here produce Partial matches.</p>

              @for (mapping of compareMappings(); track $index; let i = $index) {
                <div class="row g-2 mb-2 align-items-center">
                  <div class="col-md-5">
                    <select class="form-select" [(ngModel)]="mapping.sourceColumn" (ngModelChange)="triggerUpdate()">
                      <option value="">-- {{ sourceFileName() || 'Source' }} Column --</option>
                      @for (h of sourcePreview()?.headers || []; track h) {
                        <option [value]="h">{{ h }}</option>
                      }
                    </select>
                  </div>
                  <div class="col-md-1 text-center">
                    <i class="bi bi-arrow-right text-muted"></i>
                  </div>
                  <div class="col-md-5">
                    <select class="form-select" [(ngModel)]="mapping.targetColumn" (ngModelChange)="triggerUpdate()">
                      <option value="">-- {{ targetFileName() || 'Target' }} Column --</option>
                      @for (h of targetPreview()?.headers || []; track h) {
                        <option [value]="h">{{ h }}</option>
                      }
                    </select>
                  </div>
                  <div class="col-md-1">
                    <button class="btn btn-sm btn-outline-danger" (click)="removeCompareMapping(i)">
                      <i class="bi bi-trash"></i>
                    </button>
                  </div>
                </div>
              }

              <button class="btn btn-sm btn-outline-secondary mt-1" (click)="addCompareMapping()">
                <i class="bi bi-plus me-1"></i> Add Comparison Field
              </button>
            </div>
          }

          <!-- Step 4: Confirm -->
          @if (currentStep() === 3) {
            <h6 class="fw-semibold mb-3">Confirm Upload</h6>
            <div class="row g-4">
              <div class="col-md-6">
                <div class="card-stat">
                  <small class="text-muted d-block mb-1">Source</small>
                  <div class="fw-semibold">{{ sourceFileName() }}</div>
                  <small class="text-muted">{{ sourcePreview()?.totalRows | number }} rows</small>
                </div>
              </div>
              <div class="col-md-6">
                <div class="card-stat">
                  <small class="text-muted d-block mb-1">Target</small>
                  <div class="fw-semibold">{{ targetFileName() }}</div>
                  <small class="text-muted">{{ targetPreview()?.totalRows | number }} rows</small>
                </div>
              </div>
            </div>
            <div class="mt-4">
              <h6 class="fw-semibold mb-2"><i class="bi bi-key me-1"></i> Key Fields ({{ validKeyMappings().length }})</h6>
              @for (m of validKeyMappings(); track $index) {
                <div class="d-flex align-items-center gap-2 mb-1">
                  <span class="badge bg-primary bg-opacity-25 text-primary">{{ m.sourceColumn }}</span>
                  <i class="bi bi-arrow-right text-muted"></i>
                  <span class="badge bg-primary bg-opacity-25 text-primary">{{ m.targetColumn }}</span>
                </div>
              }
            </div>
            @if (validCompareMappings().length > 0) {
              <div class="mt-3">
                <h6 class="fw-semibold mb-2"><i class="bi bi-bar-chart me-1"></i> Comparison Fields ({{ validCompareMappings().length }})</h6>
                @for (m of validCompareMappings(); track $index) {
                  <div class="d-flex align-items-center gap-2 mb-1">
                    <span class="badge bg-light text-dark">{{ m.sourceColumn }}</span>
                    <i class="bi bi-arrow-right text-muted"></i>
                    <span class="badge bg-light text-dark">{{ m.targetColumn }}</span>
                  </div>
                }
              </div>
            }
          }

          <!-- Navigation Buttons -->
          <div class="d-flex justify-content-between mt-4 pt-3 border-top">
            <button
              class="btn btn-outline-secondary"
              [disabled]="currentStep() === 0"
              (click)="prevStep()"
            >
              <i class="bi bi-chevron-left me-1"></i> Back
            </button>

            @if (currentStep() < 3) {
              <button
                class="btn btn-primary"
                [disabled]="!canProceed()"
                (click)="nextStep()"
              >
                Next <i class="bi bi-chevron-right ms-1"></i>
              </button>
            } @else {
              <button
                class="btn btn-success"
                [disabled]="uploading()"
                (click)="uploadFiles()"
              >
                @if (uploading()) {
                  <span class="spinner-border spinner-border-sm me-1"></span> Uploading...
                } @else {
                  <i class="bi bi-cloud-arrow-up me-1"></i> Upload & Start
                }
              </button>
            }
          </div>
        </div>
      </div>
    </div>
  `,
})
export class UploadWizardComponent {
  steps: StepConfig[] = [
    { label: 'Select Files' },
    { label: 'Preview Data' },
    { label: 'Map Columns' },
    { label: 'Confirm' },
  ];

  currentStep = signal(0);
  sourceFile = signal<File | null>(null);
  targetFile = signal<File | null>(null);
  sourceFileName = signal('');
  targetFileName = signal('');
  sourcePreview = signal<ParsedFileData | null>(null);
  targetPreview = signal<ParsedFileData | null>(null);

  keyMappings = signal<ColumnMapping[]>([{ sourceColumn: '', targetColumn: '', purpose: 'key' }]);
  compareMappings = signal<ColumnMapping[]>([]);

  uploading = signal(false);

  validKeyMappings = computed(() =>
    this.keyMappings().filter(m => m.sourceColumn && m.targetColumn)
  );
  validCompareMappings = computed(() =>
    this.compareMappings().filter(m => m.sourceColumn && m.targetColumn)
  );
  validMappings = computed(() => [
    ...this.validKeyMappings(),
    ...this.validCompareMappings(),
  ]);

  constructor(
    private parser: FileParserService,
    private api: ApiService,
    private notifications: NotificationService,
    private router: Router
  ) {}

  async onSourceFileSelected(file: File): Promise<void> {
    this.sourceFile.set(file);
    if (file) {
      this.sourceFileName.set(file.name);
      try {
        const data = await this.parser.parseFile(file);
        this.sourcePreview.set(data);
      } catch {
        this.notifications.error('Failed to parse source file');
      }
    } else {
      this.sourcePreview.set(null);
      this.sourceFileName.set('');
    }
  }

  async onTargetFileSelected(file: File): Promise<void> {
    this.targetFile.set(file);
    if (file) {
      this.targetFileName.set(file.name);
      try {
        const data = await this.parser.parseFile(file);
        this.targetPreview.set(data);
      } catch {
        this.notifications.error('Failed to parse target file');
      }
    } else {
      this.targetPreview.set(null);
      this.targetFileName.set('');
    }
  }

  getColumnType(data: ParsedFileData, header: string): string {
    const values = data.rows.map(r => r[header]);
    return this.parser.detectColumnType(values);
  }

  // Key mapping management
  addKeyMapping(): void {
    this.keyMappings.update(m => [...m, { sourceColumn: '', targetColumn: '', purpose: 'key' as const }]);
  }
  removeKeyMapping(index: number): void {
    this.keyMappings.update(m => m.filter((_, i) => i !== index));
  }

  // Compare mapping management
  addCompareMapping(): void {
    this.compareMappings.update(m => [...m, { sourceColumn: '', targetColumn: '', purpose: 'compare' as const }]);
  }
  removeCompareMapping(index: number): void {
    this.compareMappings.update(m => m.filter((_, i) => i !== index));
  }

  triggerUpdate(): void {
    this.keyMappings.update(m => [...m]);
    this.compareMappings.update(m => [...m]);
  }

  canProceed(): boolean {
    switch (this.currentStep()) {
      case 0: return this.sourceFile() !== null && this.targetFile() !== null;
      case 1: return this.sourcePreview() !== null && this.targetPreview() !== null;
      case 2: return this.validKeyMappings().length > 0;
      default: return true;
    }
  }

  nextStep(): void {
    if (this.canProceed()) {
      this.currentStep.update(s => s + 1);
    }
  }

  prevStep(): void {
    this.currentStep.update(s => Math.max(0, s - 1));
  }

  uploadFiles(): void {
    const source = this.sourceFile();
    const target = this.targetFile();
    if (!source || !target) return;

    this.uploading.set(true);

    this.api.upload<any>('files/upload/source', source).subscribe({
      next: (sourceResult) => {
        this.api.upload<any>('files/upload/target', target).subscribe({
          next: (targetResult) => {
            this.api.post<any>('reconciliation/start', {
              sourceFileId: sourceResult.id,
              targetFileId: targetResult.id,
              sourceFileName: this.sourceFileName(),
              targetFileName: this.targetFileName(),
              sourceBlobPath: sourceResult.blobPath,
              targetBlobPath: targetResult.blobPath,
              sourceFileType: source.name.split('.').pop(),
              targetFileType: target.name.split('.').pop(),
              sourceRowCount: sourceResult.rowCount,
              targetRowCount: targetResult.rowCount,
              ruleIds: [],
              columnMappings: this.validMappings(),
            }).subscribe({
              next: (job) => {
                this.api.post<any>(`reconciliation/process/${job.id}`, {}).subscribe({
                  next: () => {
                    this.uploading.set(false);
                    this.notifications.success('Reconciliation started!');
                    this.router.navigate(['/reconciliation', job.id]);
                  },
                  error: () => {
                    this.uploading.set(false);
                    this.notifications.warning('Files uploaded, but processing did not start automatically');
                    this.router.navigate(['/reconciliation', job.id]);
                  },
                });
              },
              error: () => {
                this.uploading.set(false);
                this.notifications.error('Failed to start reconciliation');
              },
            });
          },
          error: () => {
            this.uploading.set(false);
            this.notifications.error('Failed to upload target file');
          },
        });
      },
      error: () => {
        this.uploading.set(false);
        this.notifications.error('Failed to upload source file');
      },
    });
  }
}
