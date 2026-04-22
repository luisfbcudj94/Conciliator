import { Component, ChangeDetectionStrategy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../../core/auth/auth.service';

@Component({
  selector: 'app-pricing',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './pricing.component.html',
  styleUrl: './pricing.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PricingComponent {
  constructor(public auth: AuthService) {}

  readonly plans = [
    {
      name: 'Starter',
      price: '$49',
      period: '/month',
      description: 'For small teams getting started with data reconciliation.',
      cta: 'Start Free Trial',
      ctaAction: 'signup',
      highlight: false,
      features: [
        'Up to 100,000 rows/month',
        'Files up to 50 MB',
        'Exact matching',
        '1 concurrent job',
        '1 user',
        '30-day data retention',
        'CSV & XLSX support',
      ],
    },
    {
      name: 'Pro',
      price: '$199',
      period: '/month',
      description: 'For growing teams that need advanced matching and exports.',
      cta: 'Start Free Trial',
      ctaAction: 'signup',
      highlight: true,
      features: [
        'Up to 1,000,000 rows/month',
        'Files up to 250 MB',
        'All match types (Exact, Fuzzy, Numeric, Pattern)',
        '3 concurrent jobs',
        '5 users',
        'Export to CSV/Excel',
        '90-day data retention',
        'Data transformations',
      ],
    },
    {
      name: 'Business',
      price: '$799',
      period: '/month',
      description: 'For organizations with high-volume reconciliation needs.',
      cta: 'Start Free Trial',
      ctaAction: 'signup',
      highlight: false,
      features: [
        'Up to 10,000,000 rows/month',
        'Files up to 1 GB',
        'All match types',
        '10 concurrent jobs',
        '25 users',
        'Full API access',
        'Webhooks & SFTP connectors',
        'Scheduled reconciliations',
        '1-year data retention',
      ],
    },
    {
      name: 'Enterprise',
      price: 'Custom',
      period: '',
      description: 'For large organizations with demanding SLA requirements.',
      cta: 'Contact Sales',
      ctaAction: 'contact',
      highlight: false,
      features: [
        'Unlimited rows',
        'Files up to 5 GB',
        'All match types + custom strategies',
        'Unlimited jobs & users',
        'SSO (SAML/OIDC)',
        'Dedicated support & SLA',
        'Audit logging & compliance',
        'Custom data retention',
        'On-premise deployment option',
      ],
    },
  ];

  handleCta(action: string): void {
    if (action === 'signup') {
      this.auth.signup();
    } else if (action === 'contact') {
      document.getElementById('contact')?.scrollIntoView({ behavior: 'smooth' });
    }
  }
}
