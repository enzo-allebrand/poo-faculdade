import { HttpErrorResponse } from '@angular/common/http';

export function formatCurrencyBRL(value: number | null | undefined): string {
  return new Intl.NumberFormat('pt-BR', {
    style: 'currency',
    currency: 'BRL',
  }).format(value ?? 0);
}

export function extractErrorMessage(err: unknown, fallback = 'Ocorreu um erro inesperado.'): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) {
      return 'Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.';
    }
    const body = err.error;
    if (body && typeof body === 'object') {
      if (typeof body.message === 'string' && body.message.trim()) {
        return body.message;
      }
      if (Array.isArray(body.errors) && body.errors.length > 0) {
        return body.errors.filter((e: unknown) => typeof e === 'string' && e.trim()).join(' ');
      }
      if (Array.isArray(body.violations) && body.violations.length > 0) {
        return body.violations.map((v: { message?: string }) => v.message).filter(Boolean).join(' ');
      }
    }
    if (err.status >= 500) {
      return 'Erro interno no servidor. Tente novamente em instantes.';
    }
    if (typeof body === 'string' && body.trim() && !body.trim().startsWith('<')) {
      return body;
    }
  }
  return fallback;
}
