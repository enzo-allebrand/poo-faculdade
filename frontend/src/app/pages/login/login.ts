import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { extractErrorMessage } from '../../core/format.utils';
import { BrandLogoComponent } from '../../shared/brand-logo';

@Component({
  selector: 'app-login',
  imports: [FormsModule, BrandLogoComponent],
  templateUrl: './login.html',
})
export class LoginPage {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  readonly mode = signal<'login' | 'register'>('login');
  readonly loading = signal(false);
  readonly error = signal('');
  readonly showPassword = signal(false);

  nome = '';
  email = '';
  senha = '';

  toggleMode(nextMode: 'login' | 'register'): void {
    this.mode.set(nextMode);
    this.error.set('');
  }

  submit(): void {
    const email = this.email.trim();
    const nome = this.nome.trim();

    if (this.mode() === 'register' && !nome) {
      this.error.set('Informe seu nome completo.');
      return;
    }
    if (!email || !email.includes('@')) {
      this.error.set('Informe um endereço de e-mail válido.');
      return;
    }
    if (!this.senha || this.senha.length < 6) {
      this.error.set('A senha deve ter pelo menos 6 caracteres.');
      return;
    }

    this.error.set('');
    this.loading.set(true);

    const request$ =
      this.mode() === 'login'
        ? this.authService.login({ email, senha: this.senha })
        : this.authService.register({ nome, email, senha: this.senha });

    request$.subscribe({
      next: () => {
        this.loading.set(false);
        this.router.navigate(['/']);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(extractErrorMessage(err, 'Não foi possível autenticar.'));
      },
    });
  }
}
