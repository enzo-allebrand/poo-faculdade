import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { extractErrorMessage, formatCurrencyBRL } from '../../core/format.utils';
import { Categoria, ContaSaldo } from '../../models/financeiro.models';
import { FinanceiroService } from '../../services/financeiro.service';

@Component({
  selector: 'app-transferencia',
  imports: [FormsModule, RouterLink],
  templateUrl: './transferencia.html',
})
export class TransferenciaPage implements OnInit {
  private readonly financeiroService = inject(FinanceiroService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly contas = signal<ContaSaldo[]>([]);
  readonly categorias = signal<Categoria[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly detalhesOpen = signal(false);
  readonly error = signal('');
  readonly feedback = signal('');
  readonly formatBRL = formatCurrencyBRL;

  readonly categoriasCompativeis = computed(() => {
    const mistas = this.categorias().filter((c) => c.tipo === 'A');
    return mistas.length > 0 ? mistas : this.categorias();
  });

  contaOrigemId: number | null = null;
  contaDestinoId: number | null = null;
  categoriaId: number | null = null;
  valor: number | null = null;
  descricao = 'Transferência entre contas';
  datatransacao = this.agoraParaInput();

  ngOnInit(): void {
    this.carregarDados();
  }

  contaOrigem(): ContaSaldo | undefined {
    return this.contas().find((c) => c.id === this.contaOrigemId);
  }

  contaDestino(): ContaSaldo | undefined {
    return this.contas().find((c) => c.id === this.contaDestinoId);
  }

  valorNumerico(): number {
    const v = Number(this.valor);
    return Number.isFinite(v) && v > 0 ? v : 0;
  }

  saldoOrigemProjetado(): number {
    const origem = this.contaOrigem();
    return (origem ? Number(origem.saldoAtual) : 0) - this.valorNumerico();
  }

  saldoDestinoProjetado(): number {
    const destino = this.contaDestino();
    return (destino ? Number(destino.saldoAtual) : 0) + this.valorNumerico();
  }

  inverterContas(): void {
    const origem = this.contaOrigemId;
    this.contaOrigemId = this.contaDestinoId;
    this.contaDestinoId = origem;
  }

  carregarDados(silencioso = false): void {
    if (!silencioso) {
      this.loading.set(true);
    }
    forkJoin({
      contas: this.financeiroService.listarContas(),
      categorias: this.financeiroService.listarCategorias(),
    }).subscribe({
      next: ({ contas, categorias }) => {
        this.contas.set(contas);
        this.categorias.set(categorias);
        if (!this.contaOrigemId && contas.length >= 1) this.contaOrigemId = contas[0].id;
        if (!this.contaDestinoId && contas.length >= 2) this.contaDestinoId = contas[1].id;
        if (!this.categoriaId) {
          const catTransf = categorias.find(
            (c) => c.tipo === 'A' && c.descricao.toLowerCase().startsWith('transfer'),
          );
          if (catTransf) this.categoriaId = catTransf.id;
        }
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err, 'Erro ao carregar contas e categorias.'));
        this.loading.set(false);
      },
    });
  }

  transferir(): void {
    if (!this.contaOrigemId || !this.contaDestinoId || this.valorNumerico() <= 0) {
      this.error.set('Selecione as contas de origem e destino e informe um valor válido.');
      return;
    }
    if (this.contaOrigemId === this.contaDestinoId) {
      this.error.set('As contas de origem e destino devem ser diferentes.');
      return;
    }

    this.error.set('');
    this.feedback.set('');
    this.saving.set(true);

    this.financeiroService
      .transferir({
        contaOrigemId: Number(this.contaOrigemId),
        contaDestinoId: Number(this.contaDestinoId),
        categoriaId: this.categoriaId ? Number(this.categoriaId) : null,
        valor: this.valorNumerico(),
        descricao: this.descricao.trim() || 'Transferência entre contas',
        datatransacao: this.datatransacao ? `${this.datatransacao}:00`.slice(0, 19) : undefined,
      })
      .subscribe({
        next: (res) => {
          this.feedback.set('Transferência enviada para processamento...');
          this.valor = null;
          this.financeiroService
            .aguardarProcessamento(res.correlationId)
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe({
              next: (status) => {
                this.saving.set(false);
                if (status.status === 'PROCESSADO') {
                  this.feedback.set('Transferência registrada com sucesso.');
                  this.carregarDados(true);
                } else if (status.status === 'ERRO') {
                  this.feedback.set('');
                  this.error.set(status.message || 'Falha ao processar a transferência.');
                } else {
                  this.feedback.set(
                    'Transferência enviada para processamento. Atualize em instantes se os saldos ainda não refletirem.',
                  );
                  this.carregarDados(true);
                }
              },
              error: () => {
                this.saving.set(false);
                this.feedback.set(
                  'Transferência enviada para processamento. Atualize em instantes para conferir.',
                );
                this.carregarDados(true);
              },
            });
        },
        error: (err) => {
          this.saving.set(false);
          this.error.set(extractErrorMessage(err, 'Não foi possível realizar a transferência.'));
        },
      });
  }

  irParaTransacoes(): void {
    this.router.navigate(['/transacoes']);
  }

  private agoraParaInput(): string {
    const now = new Date();
    const offset = now.getTimezoneOffset() * 60000;
    return new Date(now.getTime() - offset).toISOString().slice(0, 16);
  }
}
