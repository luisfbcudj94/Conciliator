import { Component, input } from '@angular/core';

export interface StepConfig {
  label: string;
  icon?: string;
}

@Component({
  selector: 'app-stepper',
  standalone: true,
  template: `
    <div class="stepper mb-4">
      @for (step of steps(); track step.label; let i = $index; let last = $last) {
        <div
          class="step"
          [class.active]="i === currentStep()"
          [class.completed]="i < currentStep()"
        >
          <div class="step-number">
            @if (i < currentStep()) {
              <i class="bi bi-check"></i>
            } @else {
              {{ i + 1 }}
            }
          </div>
          <span class="step-label d-none d-md-inline">{{ step.label }}</span>
        </div>
        @if (!last) {
          <div
            class="step-connector"
            [class.active]="i === currentStep()"
            [class.completed]="i < currentStep()"
          ></div>
        }
      }
    </div>
  `,
})
export class StepperComponent {
  steps = input.required<StepConfig[]>();
  currentStep = input(0);
}
