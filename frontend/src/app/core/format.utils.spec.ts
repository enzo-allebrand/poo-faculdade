import { HttpErrorResponse } from '@angular/common/http';
import { extractErrorMessage } from './format.utils';

describe('extractErrorMessage', () => {
  it('não menciona localhost em erros de conexão (status 0)', () => {
    const err = new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' });
    const msg = extractErrorMessage(err);
    expect(msg).not.toContain('localhost');
    expect(msg).toContain('conectar');
  });

  it('extrai campo message do ErrorResponse JSON', () => {
    const err = new HttpErrorResponse({
      status: 400,
      error: { message: 'Valor inválido.', errors: ['Valor inválido.'] },
    });
    expect(extractErrorMessage(err)).toBe('Valor inválido.');
  });

  it('não exibe texto bruto em respostas 500', () => {
    const err = new HttpErrorResponse({
      status: 500,
      error: '500 - Internal Server Error Stacktrace...',
    });
    const msg = extractErrorMessage(err);
    expect(msg).not.toContain('Stacktrace');
    expect(msg).toContain('Erro interno');
  });
});
