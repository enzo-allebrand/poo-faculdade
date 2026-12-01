import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { extractErrorMessage, formatCurrencyBRL } from '../../core/format.utils';
import { ContaSaldo } from '../../models/financeiro.models';
import { FinanceiroService } from '../../services/financeiro.service';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog';

@Component({
  selector: 'app-contas',
  imports: [FormsModule, RouterLink, ConfirmDialogComponent],
  templateUrl: './contas.html',
})
export class ContasPage implements OnInit {
  private readonly financeiroService = inject(FinanceiroService);

  readonly contas = signal<ContaSaldo[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly deleting = signal(false);
  readonly error = signal('');
  readonly feedback = signal('');
  readonly editandoId = signal<number | null>(null);
  readonly contaParaExcluir = signal<ContaSaldo | null>(null);
  readonly formatBRL = formatCurrencyBRL;

  readonly totalSaldoInicial = computed(() =>
    this.contas().reduce((acc, c) => acc + Number(c.saldoInicial), 0),
  );
  readonly totalReceitas = computed(() =>
    this.contas().reduce((acc, c) => acc + Number(c.totalReceitas), 0),
  );
  readonly totalDespesas = computed(() =>
    this.contas().reduce((acc, c) => acc + Number(c.totalDespesas), 0),
  );
  readonly totalSaldoAtual = computed(() =>
    this.contas().reduce((acc, c) => acc + Number(c.saldoAtual), 0),
  );

  readonly mensagemExclusao = computed(() => {
    const conta = this.contaParaExcluir();
    if (!conta) return '';
    return `Deseja excluir a conta "${conta.descricao}"? Contas que possuem lançamentos vinculados não podem ser removidas.`;
  });

  descricao = '';
  saldoInicial = 0;

  ngOnInit(): void {
    this.carregar();
  }

  carregar(): void {
    this.loading.set(true);
    this.financeiroService.listarContas().subscribe({
      next: (lista) => {
        this.contas.set(lista);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err, 'Erro ao carregar contas.'));
        this.loading.set(false);
      },
    });
  }

  salvar(): void {
    const nome = this.descricao.trim();
    if (!nome) {
      this.error.set('Informe o nome da conta.');
      return;
    }

    this.error.set('');
    this.feedback.set('');
    this.saving.set(true);

    const payload = {
      descricao: nome,
      saldoInicial: Number(this.saldoInicial) || 0,
    };

    const id = this.editandoId();
    const request$ = id
      ? this.financeiroService.atualizarConta(id, payload)
      : this.financeiroService.criarConta(payload);

    request$.subscribe({
      next: () => {
        this.saving.set(false);
        this.feedback.set(id ? 'Conta atualizada com sucesso.' : 'Conta cadastrada com sucesso.');
        this.limparFormulario();
        this.carregar();
      },
      error: (err) => {
        this.saving.set(false);
        this.error.set(extractErrorMessage(err, 'Não foi possível salvar a conta.'));
      },
    });
  }

  editar(conta: ContaSaldo): void {
    this.editandoId.set(conta.id);
    this.descricao = conta.descricao;
    this.saldoInicial = conta.saldoInicial;
    this.error.set('');
    this.feedback.set('');
  }

  solicitarExclusao(conta: ContaSaldo): void {
    this.contaParaExcluir.set(conta);
  }

  cancelarExclusao(): void {
    this.contaParaExcluir.set(null);
  }

  confirmarExclusao(): void {
    const conta = this.contaParaExcluir();
    if (!conta) return;

    this.deleting.set(true);
    this.error.set('');
    this.feedback.set('');
    this.financeiroService.excluirConta(conta.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.contaParaExcluir.set(null);
        if (this.editandoId() === conta.id) {
          this.limparFormulario();
        }
        this.feedback.set('Conta excluída com sucesso.');
        this.carregar();
      },
      error: (err) => {
        this.deleting.set(false);
        this.contaParaExcluir.set(null);
        this.error.set(extractErrorMessage(err, 'Não foi possível excluir a conta.'));
      },
    });
  }

  limparFormulario(): void {
    this.editandoId.set(null);
    this.descricao = '';
    this.saldoInicial = 0;
  }
}
