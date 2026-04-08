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
                  <small class="text-muted mt-2 d-block">
                    <i class="bi bi-check-circle text-success me-1"></i>
                    {{ sourcePreview()!.totalRows | number }} rows, {{ sourcePreview()!.headers.length }} columns detected
                  </small>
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
                  <small class="text-muted mt-2 d-block">
                    <i class="bi bi-check-circle text-success me-1"></i>
                    {{ targetPreview()!.totalRows | number }} rows, {{ targetPreview()!.headers.length }} columns detected
                  </small>
                }
              </div>
            </div>
          }

          <!-- Step 2: Preview & Data Types -->
          @if (currentStep() === 1) {
            <div class="row g-4">
              <div class="col-md-6">
                <h6 class="fw-semibold mb-3">Source Preview</h6>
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
                <h6 class="fw-semibold mb-3">Target Preview</h6>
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

          <!-- Step 3: Column Mapping -->
          @if (currentStep() === 2) {
            <h6 class="fw-semibold mb-3">Map Source Columns to Target Columns</h6>
            <p class="text-muted mb-3">Define which columns from the source correspond to columns in the target</p>

            @for (mapping of columnMappings(); track $index; let i = $index) {
              <div class="row g-2 mb-2 align-items-center">
                <div class="col-md-5">
                  <select class="form-select" [(ngModel)]="mapping.sourceColumn" (ngModelChange)="updateMappings()">
                    <option value="">-- Source Column --</option>
                    @for (h of sourcePreview()?.headers || []; track h) {
                      <option [value]="h">{{ h }}</option>
                    }
                  </select>
                </div>
                <div class="col-md-1 text-center">
                  <i class="bi bi-arrow-right text-muted"></i>
                </div>
                <div class="col-md-5">
                  <select class="form-select" [(ngModel)]="mapping.targetColumn" (ngModelChange)="updateMappings()">
                    <option value="">-- Target Column --</option>
                    @for (h of targetPreview()?.headers || []; track h) {
                      <option [value]="h">{{ h }}</option>
                    }
                  </select>
                </div>
                <div class="col-md-1">
                  <button class="btn btn-sm btn-outline-danger" (click)="removeMapping(i)">
                    <i class="bi bi-trash"></i>
                  </button>
                </div>
              </div>
            }

            <button class="btn btn-sm btn-outline-primary mt-2" (click)="addMapping()">
              <i class="bi bi-plus me-1"></i> Add Mapping
            </button>
          }

          <!-- Step 4: Confirm -->
          @if (currentStep() === 3) {
            <h6 class="fw-semibold mb-3">Confirm Upload</h6>
            <div class="row g-4">
              <div class="col-md-6">
                <div class="card-stat">
                  <small class="text-muted d-block mb-1">Source File</small>
                  <div class="fw-semibold">{{ sourceFile()?.name }}</div>
                  <small class="text-muted">{{ sourcePreview()?.totalRows | number }} rows</small>
                </div>
              </div>
              <div class="col-md-6">
                <div class="card-stat">
                  <small class="text-muted d-block mb-1">Target File</small>
                  <div class="fw-semibold">{{ targetFile()?.name }}</div>
                  <small class="text-muted">{{ targetPreview()?.totalRows | number }} rows</small>
                </div>
              </div>
            </div>
            <div class="mt-4">
              <h6 class="fw-semibold mb-2">Column Mappings ({{ validMappings().length }})</h6>
              @for (m of validMappings(); track $index) {
                <div class="d-flex align-items-center gap-2 mb-1">
                  <span class="badge bg-light text-dark">{{ m.sourceColumn }}</span>
                  <i class="bi bi-arrow-right text-muted"></i>
                  <span class="badge bg-light text-dark">{{ m.targetColumn }}</span>
                </div>
              }
            </div>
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
  sourcePreview = signal<ParsedFileData | null>(null);
  targetPreview = signal<ParsedFileData | null>(null);
  columnMappings = signal<ColumnMapping[]>([{ sourceColumn: '', targetColumn: '' }]);
  uploading = signal(false);

  validMappings = computed(() =>
    this.columnMappings().filter(m => m.sourceColumn && m.targetColumn)
  );

  constructor(
    private parser: FileParserService,
    private api: ApiService,
    private notifications: NotificationService,
    private router: Router
  ) {}

  async onSourceFileSelected(file: File): Promise<void> {
    this.sourceFile.set(file);
    if (file) {
      try {
        const data = await this.parser.parseFile(file);
        this.sourcePreview.set(data);
      } catch {
        this.notifications.error('Failed to parse source file');
      }
    } else {
      this.sourcePreview.set(null);
    }
  }

  async onTargetFileSelected(file: File): Promise<void> {
    this.targetFile.set(file);
    if (file) {
      try {
        const data = await this.parser.parseFile(file);
        this.targetPreview.set(data);
      } catch {
        this.notifications.error('Failed to parse target file');
      }
    } else {
      this.targetPreview.set(null);
    }
  }

  getColumnType(data: ParsedFileData, header: string): string {
    const values = data.rows.map(r => r[header]);
    return this.parser.detectColumnType(values);
  }

  addMapping(): void {
    this.columnMappings.update(m => [...m, { sourceColumn: '', targetColumn: '' }]);
  }

  removeMapping(index: number): void {
    this.columnMappings.update(m => m.filter((_, i) => i !== index));
  }

  updateMappings(): void {
    // Trigger reactivity
    this.columnMappings.update(m => [...m]);
  }

  canProceed(): boolean {
    switch (this.currentStep()) {
      case 0: return this.sourceFile() !== null && this.targetFile() !== null;
      case 1: return this.sourcePreview() !== null && this.targetPreview() !== null;
      case 2: return this.validMappings().length > 0;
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

    // Upload source
    this.api.upload<any>('files/upload/source', source).subscribe({
      next: (sourceResult) => {
        // Upload target
        this.api.upload<any>('files/upload/target', target).subscribe({
          next: (targetResult) => {
            // Start reconciliation
            this.api.post<any>('reconciliation/start', {
              sourceFileId: sourceResult.id,
              targetFileId: targetResult.id,
              sourceFileName: source.name,
              targetFileName: target.name,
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
                this.uploading.set(false);
                this.notifications.success('Reconciliation started!');
                this.router.navigate(['/reconciliation', job.id]);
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
