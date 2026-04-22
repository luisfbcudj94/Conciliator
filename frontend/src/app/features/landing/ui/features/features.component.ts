import { Component, ChangeDetectionStrategy } from '@angular/core';

@Component({
  selector: 'app-features',
  standalone: true,
  templateUrl: './features.component.html',
  styleUrl: './features.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeaturesComponent {
  readonly features = [
    {
      icon: 'bi-bullseye',
      title: 'Smart Matching',
      description:
        'Compare records with Exact, Fuzzy, Numeric, and Pattern matching strategies tailored to your data.',
    },
    {
      icon: 'bi-wrench-adjustable',
      title: 'Data Transformations',
      description:
        'Normalize data before comparison with Trim, Uppercase, Regex Replace, and custom transformations.',
    },
    {
      icon: 'bi-lightning-charge',
      title: 'High-Volume Processing',
      description:
        'Handle 500K+ rows effortlessly with parallel chunk processing and optimized matching algorithms.',
    },
    {
      icon: 'bi-activity',
      title: 'Real-Time Progress',
      description:
        'Track reconciliation jobs live with chunk-by-chunk progress updates and estimated completion.',
    },
    {
      icon: 'bi-sliders2',
      title: 'Flexible Rules Engine',
      description:
        'Configure matching rules with priorities, tolerances, exclusions, and field-level transformations.',
    },
    {
      icon: 'bi-bar-chart-line',
      title: 'Detailed Results',
      description:
        'Drill down into field-level match rates, filter by status, and export results for further analysis.',
    },
  ];
}
