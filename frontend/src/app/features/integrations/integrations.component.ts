import { Component, OnInit, signal, ChangeDetectionStrategy, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/services/api.service';
import { NotificationService } from '../../core/services/notification.service';

interface ChatConfig {
  slackWebhookUrl?: string;
  teamsWebhookUrl?: string;
  isActive: boolean;
  notifyOnComplete: boolean;
  notifyOnFailure: boolean;
  matchRateAlertThreshold?: number;
}

interface MaskingConfig {
  enabled: boolean;
  autoDetectPii: boolean;
  excludeFields: string[];
  additionalSensitiveFields: string[];
}

@Component({
  selector: 'app-integrations',
  standalone: true,
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="container-fluid">
      <h4 class="fw-bold mb-4">Integrations</h4>

      <ul class="nav nav-tabs mb-4">
        <li class="nav-item">
          <button class="nav-link" [class.active]="activeTab() === 'chat'" (click)="activeTab.set('chat')">
            <i class="bi bi-chat-dots me-1"></i> Slack / Teams
          </button>
        </li>
        <li class="nav-item">
          <button class="nav-link" [class.active]="activeTab() === 'masking'" (click)="activeTab.set('masking')">
            <i class="bi bi-shield-lock me-1"></i> Data Masking (PII)
          </button>
        </li>
      </ul>

      <!-- Slack / Teams Tab -->
      @if (activeTab() === 'chat') {
        <div class="card border-0 shadow-sm">
          <div class="card-body">
            <h6 class="fw-semibold mb-3">Chat Notifications</h6>
            <p class="text-muted small">Get real-time reconciliation alerts in Slack or Microsoft Teams.</p>

            <div class="form-check form-switch mb-3">
              <input class="form-check-input" type="checkbox" id="chatActive" [(ngModel)]="chatConfig.isActive">
              <label class="form-check-label" for="chatActive">Enable chat notifications</label>
            </div>

            <div class="mb-3">
              <label class="form-label small fw-medium">Slack Webhook URL</label>
              <div class="input-group">
                <span class="input-group-text"><i class="bi bi-slack"></i></span>
                <input type="url" class="form-control form-control-sm" placeholder="https://hooks.slack.com/services/..."
                       [(ngModel)]="chatConfig.slackWebhookUrl">
                <button class="btn btn-outline-primary btn-sm" (click)="testWebhook('slack')">Test</button>
              </div>
            </div>

            <div class="mb-3">
              <label class="form-label small fw-medium">Microsoft Teams Webhook URL</label>
              <div class="input-group">
                <span class="input-group-text"><i class="bi bi-microsoft-teams"></i></span>
                <input type="url" class="form-control form-control-sm" placeholder="https://outlook.office.com/webhook/..."
                       [(ngModel)]="chatConfig.teamsWebhookUrl">
                <button class="btn btn-outline-primary btn-sm" (click)="testWebhook('teams')">Test</button>
              </div>
            </div>

            <div class="row g-3 mb-3">
              <div class="col-auto">
                <div class="form-check">
                  <input class="form-check-input" type="checkbox" id="notifyComplete" [(ngModel)]="chatConfig.notifyOnComplete">
                  <label class="form-check-label small" for="notifyComplete">Notify on job completion</label>
                </div>
              </div>
              <div class="col-auto">
                <div class="form-check">
                  <input class="form-check-input" type="checkbox" id="notifyFailure" [(ngModel)]="chatConfig.notifyOnFailure">
                  <label class="form-check-label small" for="notifyFailure">Notify on job failure</label>
                </div>
              </div>
            </div>

            <div class="mb-3">
              <label class="form-label small fw-medium">Match Rate Alert Threshold (%)</label>
              <input type="number" class="form-control form-control-sm" style="width: 120px;"
                     placeholder="e.g. 90" [(ngModel)]="chatConfig.matchRateAlertThreshold" min="0" max="100">
              <div class="form-text">Alert when match rate drops below this value.</div>
            </div>

            <button class="btn btn-primary btn-sm" (click)="saveChatConfig()">
              <i class="bi bi-check-lg me-1"></i> Save Configuration
            </button>
          </div>
        </div>
      }

      <!-- Data Masking Tab -->
      @if (activeTab() === 'masking') {
        <div class="card border-0 shadow-sm">
          <div class="card-body">
            <h6 class="fw-semibold mb-3">PII Data Masking</h6>
            <p class="text-muted small">
              Automatically mask personally identifiable information (emails, SSNs, phone numbers, names)
              in reconciliation results. Required for GDPR, HIPAA, and SOC2 compliance.
            </p>

            <div class="form-check form-switch mb-3">
              <input class="form-check-input" type="checkbox" id="maskingEnabled" [(ngModel)]="maskingConfig.enabled">
              <label class="form-check-label" for="maskingEnabled">Enable PII masking</label>
            </div>

            <div class="form-check form-switch mb-3">
              <input class="form-check-input" type="checkbox" id="autoDetect" [(ngModel)]="maskingConfig.autoDetectPii">
              <label class="form-check-label" for="autoDetect">Auto-detect PII patterns in values</label>
              <div class="form-text">Scans all field values for emails, SSNs, credit card numbers, and phone numbers.</div>
            </div>

            <div class="alert alert-info small">
              <i class="bi bi-info-circle me-1"></i>
              Fields auto-detected as sensitive: email, SSN, phone, name, address, DOB, account number, Member ID.
              Add custom sensitive fields below.
            </div>

            <button class="btn btn-primary btn-sm" (click)="saveMaskingConfig()">
              <i class="bi bi-check-lg me-1"></i> Save Configuration
            </button>
          </div>
        </div>
      }
    </div>
  `,
})
export class IntegrationsComponent implements OnInit {
  private api = inject(ApiService);
  private notifications = inject(NotificationService);

  activeTab = signal('chat');

  chatConfig: ChatConfig = {
    isActive: false,
    notifyOnComplete: true,
    notifyOnFailure: true,
  };

  maskingConfig: MaskingConfig = {
    enabled: false,
    autoDetectPii: true,
    excludeFields: [],
    additionalSensitiveFields: [],
  };

  ngOnInit(): void {
    this.api.get<ChatConfig>('integrations/chat').subscribe({
      next: (c: ChatConfig) => this.chatConfig = { ...this.chatConfig, ...c },
    });
    this.api.get<MaskingConfig>('integrations/masking').subscribe({
      next: (c: MaskingConfig) => this.maskingConfig = { ...this.maskingConfig, ...c },
    });
  }

  saveChatConfig(): void {
    this.api.put<ChatConfig>('integrations/chat', this.chatConfig).subscribe({
      next: () => this.notifications.success('Chat integration saved'),
    });
  }

  saveMaskingConfig(): void {
    this.api.put<MaskingConfig>('integrations/masking', this.maskingConfig).subscribe({
      next: () => this.notifications.success('Masking configuration saved'),
    });
  }

  testWebhook(type: string): void {
    const url = type === 'slack' ? this.chatConfig.slackWebhookUrl : this.chatConfig.teamsWebhookUrl;
    if (!url) {
      this.notifications.error('Please enter a webhook URL first');
      return;
    }

    this.api.post<{ success: boolean; message: string }>('integrations/chat/test', { url, type }).subscribe({
      next: (res: { success: boolean; message: string }) => {
        if (res.success) this.notifications.success(res.message);
        else this.notifications.error(res.message);
      },
    });
  }
}
