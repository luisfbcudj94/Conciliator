import { Component, input } from '@angular/core';
import { MatchStatus } from '../../../core/models/api-response.model';

@Component({
  selector: 'app-status-badge',
  standalone: true,
  template: `
    <span
      class="badge rounded-pill"
      [class.bg-success]="status() === 'Exact'"
      [class.bg-warning]="status() === 'Partial'"
      [class.bg-danger]="status() === 'Unmatched'"
      [class.bg-primary]="status() === 'Processing'"
      [class.bg-secondary]="status() === 'Queued'"
      [class.text-dark]="status() === 'Partial'"
    >
      {{ status() }}
    </span>
  `,
})
export class StatusBadgeComponent {
  status = input.required<string>();
}
