import { Component, OnInit, signal } from '@angular/core';
import { FormsModule, ReactiveFormsModule, FormGroup, FormControl, Validators } from '@angular/forms';
import { ApiService } from '../../../../core/services/api.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { ReconciliationRule, MatchType, TransformationType } from '../../../../core/models/api-response.model';

@Component({
  selector: 'app-rule-list',
  standalone: true,
  imports: [FormsModule, ReactiveFormsModule],
  template: `
    <div class="container-fluid">
      <div class="d-flex justify-content-between align-items-center mb-4">
        <div>
          <h4 class="fw-bold mb-1">Reconciliation Rules</h4>
          <p class="text-muted mb-0">Configure matching rules, transformations, and exclusions</p>
        </div>
        <button class="btn btn-primary" (click)="showEditor = true; resetForm()">
          <i class="bi bi-plus-lg me-1"></i> New Rule
        </button>
      </div>

      <!-- Rule List -->
      <div class="card border-0 shadow-sm">
        <div class="card-body p-0">
          @if (rules().length === 0) {
            <div class="text-center py-5 text-muted">
              <i class="bi bi-sliders fs-1 d-block mb-2"></i>
              <p>No rules configured yet</p>
              <button class="btn btn-sm btn-outline-primary" (click)="showEditor = true; resetForm()">Create your first rule</button>
            </div>
          } @else {
            <div class="table-responsive">
              <table class="table table-hover mb-0">
                <thead class="table-light">
                  <tr>
                    <th>Priority</th>
                    <th>Name</th>
                    <th>Source Field</th>
                    <th>Target Field</th>
                    <th>Match Type</th>
                    <th>Transformations</th>
                    <th>Active</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (rule of rules(); track rule.id) {
                    <tr>
                      <td><span class="badge bg-light text-dark">{{ rule.priority }}</span></td>
                      <td class="fw-medium">{{ rule.name }}</td>
                      <td><code>{{ rule.sourceField }}</code></td>
                      <td><code>{{ rule.targetField }}</code></td>
                      <td><span class="badge bg-primary">{{ rule.matchType }}</span></td>
                      <td>
                        @for (t of rule.transformations; track $index) {
                          <span class="badge bg-secondary me-1">{{ t.type }}</span>
                        }
                        @if (rule.transformations.length === 0) {
                          <span class="text-muted">None</span>
                        }
                      </td>
                      <td>
                        <div class="form-check form-switch">
                          <input class="form-check-input" type="checkbox" [checked]="rule.isActive"
                            (change)="toggleActive(rule)">
                        </div>
                      </td>
                      <td>
                        <div class="btn-group btn-group-sm">
                          <button class="btn btn-outline-primary" (click)="editRule(rule)">
                            <i class="bi bi-pencil"></i>
                          </button>
                          <button class="btn btn-outline-danger" (click)="deleteRule(rule.id)">
                            <i class="bi bi-trash"></i>
                          </button>
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </div>
      </div>

      <!-- Rule Editor Modal -->
      @if (showEditor) {
        <div class="modal show d-block" tabindex="-1" style="background: rgba(0,0,0,0.5);">
          <div class="modal-dialog modal-lg">
            <div class="modal-content">
              <div class="modal-header">
                <h5 class="modal-title">{{ editingId() ? 'Edit Rule' : 'New Rule' }}</h5>
                <button type="button" class="btn-close" (click)="showEditor = false"></button>
              </div>
              <div class="modal-body">
                <form [formGroup]="ruleForm">
                  <div class="row g-3">
                    <div class="col-md-6">
                      <label class="form-label">Rule Name</label>
                      <input type="text" class="form-control" formControlName="name" placeholder="e.g. Match by ID">
                    </div>
                    <div class="col-md-6">
                      <label class="form-label">Priority</label>
                      <input type="number" class="form-control" formControlName="priority" min="1">
                    </div>
                    <div class="col-md-6">
                      <label class="form-label">Source Field</label>
                      <input type="text" class="form-control" formControlName="sourceField" placeholder="Column name in source">
                    </div>
                    <div class="col-md-6">
                      <label class="form-label">Target Field</label>
                      <input type="text" class="form-control" formControlName="targetField" placeholder="Column name in target">
                    </div>
                    <div class="col-md-6">
                      <label class="form-label">Match Type</label>
                      <select class="form-select" formControlName="matchType">
                        @for (t of matchTypes; track t) {
                          <option [value]="t">{{ t }}</option>
                        }
                      </select>
                    </div>
                    <div class="col-md-6">
                      <label class="form-label">Tolerance (for Numeric/Fuzzy)</label>
                      <input type="number" class="form-control" formControlName="tolerance" step="0.01" min="0">
                    </div>
                    <div class="col-12">
                      <label class="form-label">Transformations</label>
                      <div class="d-flex flex-wrap gap-2">
                        @for (t of transformationTypes; track t) {
                          <button
                            type="button"
                            class="btn btn-sm"
                            [class.btn-primary]="isTransformationSelected(t)"
                            [class.btn-outline-secondary]="!isTransformationSelected(t)"
                            (click)="toggleTransformation(t)"
                          >
                            {{ t }}
                          </button>
                        }
                      </div>
                    </div>
                  </div>
                </form>
              </div>
              <div class="modal-footer">
                <button type="button" class="btn btn-outline-secondary" (click)="showEditor = false">Cancel</button>
                <button type="button" class="btn btn-primary" [disabled]="ruleForm.invalid" (click)="saveRule()">
                  {{ editingId() ? 'Update' : 'Create' }}
                </button>
              </div>
            </div>
          </div>
        </div>
      }
    </div>
  `,
})
export class RuleListComponent implements OnInit {
  rules = signal<ReconciliationRule[]>([]);
  showEditor = false;
  editingId = signal<string | null>(null);
  selectedTransformations = signal<TransformationType[]>([]);

  matchTypes: MatchType[] = ['Exact', 'Fuzzy', 'Numeric', 'Pattern'];
  transformationTypes: TransformationType[] = ['Trim', 'UpperCase', 'LowerCase', 'Replace', 'Remove', 'Regex'];

  ruleForm = new FormGroup({
    name: new FormControl('', [Validators.required]),
    sourceField: new FormControl('', [Validators.required]),
    targetField: new FormControl('', [Validators.required]),
    matchType: new FormControl<MatchType>('Exact', [Validators.required]),
    tolerance: new FormControl<number | null>(null),
    priority: new FormControl(1, [Validators.required, Validators.min(1)]),
  });

  constructor(private api: ApiService, private notifications: NotificationService) {}

  ngOnInit(): void {
    this.loadRules();
  }

  loadRules(): void {
    this.api.get<ReconciliationRule[]>('rules').subscribe({
      next: (data) => this.rules.set(data),
      error: () => this.rules.set([]),
    });
  }

  resetForm(): void {
    this.editingId.set(null);
    this.selectedTransformations.set([]);
    this.ruleForm.reset({ matchType: 'Exact', priority: 1 });
  }

  editRule(rule: ReconciliationRule): void {
    this.editingId.set(rule.id);
    this.selectedTransformations.set(rule.transformations.map(t => t.type));
    this.ruleForm.patchValue({
      name: rule.name,
      sourceField: rule.sourceField,
      targetField: rule.targetField,
      matchType: rule.matchType,
      tolerance: rule.tolerance ?? null,
      priority: rule.priority,
    });
    this.showEditor = true;
  }

  isTransformationSelected(t: TransformationType): boolean {
    return this.selectedTransformations().includes(t);
  }

  toggleTransformation(t: TransformationType): void {
    this.selectedTransformations.update(list =>
      list.includes(t) ? list.filter(x => x !== t) : [...list, t]
    );
  }

  saveRule(): void {
    if (this.ruleForm.invalid) return;

    const formValue = this.ruleForm.value;
    const rule: any = {
      name: formValue.name,
      sourceField: formValue.sourceField,
      targetField: formValue.targetField,
      matchType: formValue.matchType,
      tolerance: formValue.tolerance,
      priority: formValue.priority,
      isActive: true,
      transformations: this.selectedTransformations().map(t => ({ type: t })),
      exclusions: [],
    };

    const id = this.editingId();
    if (id) {
      this.api.put(`rules/${id}`, rule).subscribe({
        next: () => {
          this.notifications.success('Rule updated');
          this.showEditor = false;
          this.loadRules();
        },
      });
    } else {
      this.api.post('rules', rule).subscribe({
        next: () => {
          this.notifications.success('Rule created');
          this.showEditor = false;
          this.loadRules();
        },
      });
    }
  }

  deleteRule(id: string): void {
    this.api.delete(`rules/${id}`).subscribe({
      next: () => {
        this.notifications.success('Rule deleted');
        this.loadRules();
      },
    });
  }

  toggleActive(rule: ReconciliationRule): void {
    rule.isActive = !rule.isActive;
    this.api.put(`rules/${rule.id}`, rule).subscribe();
  }
}
