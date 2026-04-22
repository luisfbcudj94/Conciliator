import { Injectable, signal, computed } from '@angular/core';
import { Router } from '@angular/router';
import { authConfig } from './auth.config';

export interface AuthUser {
  id: string;
  email: string;
  name: string;
  picture?: string;
  tenantId: string;
  role: string;
  plan: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly _user = signal<AuthUser | null>(null);
  private readonly _token = signal<string | null>(null);
  private readonly _loading = signal(true);

  readonly user = this._user.asReadonly();
  readonly token = this._token.asReadonly();
  readonly loading = this._loading.asReadonly();
  readonly isAuthenticated = computed(() => this._user() !== null || authConfig.devMode);

  constructor(private router: Router) {
    this.init();
  }

  private init(): void {
    if (authConfig.devMode) {
      this._user.set({
        id: 'dev-user',
        email: 'dev@conciliator.app',
        name: 'Developer',
        tenantId: 'dev-tenant',
        role: 'Owner',
        plan: 'Enterprise',
      });
      this._token.set('dev-token');
      this._loading.set(false);
      return;
    }

    // Check for stored token
    const storedToken = localStorage.getItem('conciliator_token');
    const storedUser = localStorage.getItem('conciliator_user');

    if (storedToken && storedUser) {
      try {
        this._token.set(storedToken);
        this._user.set(JSON.parse(storedUser));
      } catch {
        this.clearStorage();
      }
    }

    this._loading.set(false);
  }

  getToken(): string | null {
    return this._token();
  }

  login(): void {
    if (authConfig.devMode) {
      this.router.navigate(['/app/dashboard']);
      return;
    }

    // Auth0 Universal Login redirect
    const params = new URLSearchParams({
      response_type: 'token id_token',
      client_id: authConfig.clientId,
      redirect_uri: authConfig.redirectUri,
      audience: authConfig.audience,
      scope: 'openid profile email',
      nonce: this.generateNonce(),
    });

    window.location.href = `https://${authConfig.domain}/authorize?${params.toString()}`;
  }

  signup(): void {
    if (authConfig.devMode) {
      this.router.navigate(['/app/dashboard']);
      return;
    }

    const params = new URLSearchParams({
      response_type: 'token id_token',
      client_id: authConfig.clientId,
      redirect_uri: authConfig.redirectUri,
      audience: authConfig.audience,
      scope: 'openid profile email',
      screen_hint: 'signup',
      nonce: this.generateNonce(),
    });

    window.location.href = `https://${authConfig.domain}/authorize?${params.toString()}`;
  }

  handleCallback(): void {
    if (authConfig.devMode) {
      this.router.navigate(['/app/dashboard']);
      return;
    }

    const hash = window.location.hash.substring(1);
    const params = new URLSearchParams(hash);
    const accessToken = params.get('access_token');
    const idToken = params.get('id_token');

    if (!accessToken) {
      this.router.navigate(['/']);
      return;
    }

    this._token.set(accessToken);
    localStorage.setItem('conciliator_token', accessToken);

    // Decode ID token for user info
    if (idToken) {
      try {
        const payload = JSON.parse(atob(idToken.split('.')[1]));
        const user: AuthUser = {
          id: payload.sub || '',
          email: payload.email || '',
          name: payload.name || payload.email?.split('@')[0] || 'User',
          picture: payload.picture,
          tenantId: payload['https://conciliator.app/tenant_id'] || payload.sub || '',
          role: payload['https://conciliator.app/role'] || 'Viewer',
          plan: payload['https://conciliator.app/plan'] || 'Starter',
        };
        this._user.set(user);
        localStorage.setItem('conciliator_user', JSON.stringify(user));
      } catch {
        // Token decode failed — user will be fetched from API
      }
    }

    this.router.navigate(['/app/dashboard']);
  }

  logout(): void {
    this.clearStorage();
    this._user.set(null);
    this._token.set(null);

    if (authConfig.devMode) {
      this.router.navigate(['/']);
      return;
    }

    const params = new URLSearchParams({
      client_id: authConfig.clientId,
      returnTo: authConfig.logoutUri,
    });

    window.location.href = `https://${authConfig.domain}/v2/logout?${params.toString()}`;
  }

  private clearStorage(): void {
    localStorage.removeItem('conciliator_token');
    localStorage.removeItem('conciliator_user');
  }

  private generateNonce(): string {
    const array = new Uint8Array(16);
    crypto.getRandomValues(array);
    return Array.from(array, b => b.toString(16).padStart(2, '0')).join('');
  }
}
