import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { extractErrorMessage, formatCurrencyBRL } from '../../core/format.utils';
import {
  Categoria,
  ContaSaldo,
  TipoTransacao,
  Transacao,
  TransacaoFiltro,
} from '../../models/financeiro.models';
import { FinanceiroService } from '../../services/financeiro.service';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog';

@Component({
  selector: 'app-transacoes',
  imports: [FormsModule, DatePipe, RouterLink, ConfirmDialogComponent],
  templateUrl: './transacoes.html',
})
export class TransacoesPage implements OnInit {
  private readonly financeiroService = inject(FinanceiroService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  readonly transacoes = signal<Transacao[]>([]);
  readonly contas = signal<ContaSaldo[]>([]);
  readonly categorias = signal<Categoria[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly deleting = signal(false);
  readonly error = signal('');
  readonly feedback = signal('');
  readonly editandoId = signal<number | null>(null);
  readonly tipo = signal<TipoTransacao>('D');
  readonly transacaoParaExcluir = signal<Transacao | null>(null);
  readonly formatBRL = formatCurrencyBRL;

  readonly categoriasCompativeis = computed(() => {
    const tipoAtual = this.tipo();
    return this.categorias().filter((c) => c.tipo === 'A' || c.tipo === tipoAtual);
  });

  readonly totalReceitasFiltradas = computed(() =>
    this.transacoes()
      .filter((t) => t.tipo === 'R')
      .reduce((acc, t) => acc + Number(t.valor), 0),
  );

  readonly totalDespesasFiltradas = computed(() =>
    this.transacoes()
      .filter((t) => t.tipo === 'D')
      .reduce((acc, t) => acc + Number(t.valor), 0),
  );

  readonly saldoFiltrado = computed(
    () => this.totalReceitasFiltradas() - this.totalDespesasFiltradas(),
  );

  readonly mensagemExclusao = computed(() => {
    const t = this.transacaoParaExcluir();
    if (!t) return '';
    if (t.transferenciaId) {
      return `O lançamento "${t.descricao}" faz parte de uma transferência entre contas. Ao excluir, tanto a saída quanto a entrada correspondentes serão removidas.`;
    }
    return `Tem certeza que deseja excluir o lançamento "${t.descricao}" no valor de ${this.formatBRL(t.valor)}? Esta ação não pode ser desfeita.`;
  });

  // Filtros
  filtroContaId: number | null = null;
  filtroCategoriaId: number | null = null;
  filtroTipo: '' | TipoTransacao = '';
  filtroDataInicio = '';
  filtroDataFim = '';
  filtroBusca = '';

  // Formulário de lançamento/edição
  descricao = '';
  valor: number | null = null;
  contaId: number | null = null;
  categoriaId: number | null = null;
  datatransacao = this.agoraParaInput();

  ngOnInit(): void {
    const qp = this.route.snapshot.queryParamMap;
    const cId = qp.get('contaId');
    const catId = qp.get('categoriaId');
    if (cId) this.filtroContaId = Number(cId);
    if (catId) this.filtroCategoriaId = Number(catId);

    this.carregarBaseETransacoes();
  }

  filtrosAtivos(): number {
    let count = 0;
    if (this.filtroContaId) count++;
    if (this.filtroCategoriaId) count++;
    if (this.filtroTipo) count++;
    if (this.filtroDataInicio) count++;
    if (this.filtroDataFim) count++;
    if (this.filtroBusca.trim()) count++;
    return count;
  }

  alterarTipo(novoTipo: TipoTransacao): void {
    this.tipo.set(novoTipo);
    this.garantirCategoriaCompativel();
  }

  carregarBaseETransacoes(): void {
    this.loading.set(true);
    forkJoin({
      contas: this.financeiroService.listarContas(),
      categorias: this.financeiroService.listarCategorias(),
    }).subscribe({
      next: ({ contas, categorias }) => {
        this.contas.set(contas);
        this.categorias.set(categorias);
        if (!this.contaId && contas.length > 0) {
          this.contaId = this.filtroContaId ?? contas[0].id;
        }
        this.garantirCategoriaCompativel(this.filtroCategoriaId);
        this.buscarTransacoes();
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err, 'Erro ao carregar dados iniciais.'));
        this.loading.set(false);
      },
    });
  }

  buscarTransacoes(silencioso = false): void {
    if (!silencioso) {
      this.loading.set(true);
    }
    const filtro: TransacaoFiltro = {
      contaId: this.filtroContaId,
      categoriaId: this.filtroCategoriaId,
      tipo: this.filtroTipo,
      dataInicio: this.filtroDataInicio,
      dataFim: this.filtroDataFim,
      busca: this.filtroBusca,
    };

    this.financeiroService.listarTransacoes(filtro).subscribe({
      next: (lista) => {
        this.transacoes.set(lista);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err, 'Erro ao buscar lançamentos.'));
        this.loading.set(false);
      },
    });
  }

  limparFiltros(): void {
    this.filtroContaId = null;
    this.filtroCategoriaId = null;
    this.filtroTipo = '';
    this.filtroDataInicio = '';
    this.filtroDataFim = '';
    this.filtroBusca = '';
    this.buscarTransacoes();
  }

  salvar(): void {
    const descricaoLimpa = this.descricao.trim();
    if (!descricaoLimpa) {
      this.error.set('Informe a descrição do lançamento.');
      return;
    }
    if (!this.contaId || !this.categoriaId || !this.valor || Number(this.valor) <= 0) {
      this.error.set('Preencha conta, categoria e um valor maior que zero.');
      return;
    }

    this.error.set('');
    this.feedback.set('');
    this.saving.set(true);

    const payload = {
      descricao: descricaoLimpa,
      valor: Number(this.valor),
      tipo: this.tipo(),
      datatransacao: this.datatransacao ? `${this.datatransacao}:00`.slice(0, 19) : undefined,
      contaId: Number(this.contaId),
      categoriaId: Number(this.categoriaId),
    };

    const id = this.editandoId();
    if (id) {
      this.financeiroService.atualizarTransacao(id, payload).subscribe({
        next: () => {
          this.saving.set(false);
          this.feedback.set('Lançamento atualizado com sucesso.');
          this.limparFormulario();
          this.atualizarContasELista();
        },
        error: (err) => {
          this.saving.set(false);
          this.error.set(extractErrorMessage(err, 'Não foi possível atualizar o lançamento.'));
        },
      });
      return;
    }

    this.financeiroService.criarTransacao(payload).subscribe({
      next: (res) => {
        this.feedback.set('Lançamento enviado para processamento...');
        this.limparFormulario();
        this.financeiroService
          .aguardarProcessamento(res.correlationId)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({
            next: (status) => {
              this.saving.set(false);
              if (status.status === 'PROCESSADO') {
                this.feedback.set('Lançamento registrado com sucesso.');
                this.atualizarContasELista(true);
              } else if (status.status === 'ERRO') {
                this.feedback.set('');
                this.error.set(status.message || 'Falha ao processar o lançamento.');
              } else {
                this.feedback.set(
                  'Lançamento enviado para processamento. Atualize em instantes se ainda não aparecer.',
                );
                this.atualizarContasELista(true);
              }
            },
            error: () => {
              this.saving.set(false);
              this.feedback.set(
                'Lançamento enviado para processamento. Atualize em instantes para conferir.',
              );
              this.atualizarContasELista(true);
            },
          });
      },
      error: (err) => {
        this.saving.set(false);
        this.error.set(extractErrorMessage(err, 'Não foi possível registrar o lançamento.'));
      },
    });
  }

  editar(t: Transacao): void {
    this.editandoId.set(t.id);
    this.descricao = t.descricao;
    this.valor = t.valor;
    this.tipo.set(t.tipo);
    this.contaId = t.contaId;
    this.categoriaId = t.categoriaId;
    this.datatransacao = t.datatransacao ? t.datatransacao.slice(0, 16) : this.agoraParaInput();
    this.error.set('');
    this.feedback.set('');
  }

  solicitarExclusao(t: Transacao): void {
    this.transacaoParaExcluir.set(t);
  }

  cancelarExclusao(): void {
    this.transacaoParaExcluir.set(null);
  }

  confirmarExclusao(): void {
    const t = this.transacaoParaExcluir();
    if (!t) return;

    this.deleting.set(true);
    this.error.set('');
    this.feedback.set('');
    this.financeiroService.excluirTransacao(t.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.transacaoParaExcluir.set(null);
        if (this.editandoId() === t.id) {
          this.limparFormulario();
        }
        this.feedback.set('Lançamento excluído com sucesso.');
        this.atualizarContasELista();
      },
      error: (err) => {
        this.deleting.set(false);
        this.transacaoParaExcluir.set(null);
        this.error.set(extractErrorMessage(err, 'Não foi possível excluir o lançamento.'));
      },
    });
  }

  limparFormulario(): void {
    this.editandoId.set(null);
    this.descricao = '';
    this.valor = null;
    this.tipo.set('D');
    this.datatransacao = this.agoraParaInput();
    this.garantirCategoriaCompativel();
  }

  private atualizarContasELista(silencioso = false): void {
    this.financeiroService.listarContas().subscribe({
      next: (contas) => this.contas.set(contas),
    });
    this.buscarTransacoes(silencioso);
  }

  private garantirCategoriaCompativel(preferida?: number | null): void {
    const compativeis = this.categoriasCompativeis();
    if (compativeis.length === 0) {
      this.categoriaId = null;
      return;
    }
    const alvo = preferida ?? this.categoriaId;
    if (alvo && compativeis.some((c) => c.id === alvo)) {
      this.categoriaId = alvo;
      return;
    }
    this.categoriaId = compativeis[0].id;
  }

  private agoraParaInput(): string {
    const now = new Date();
    const offset = now.getTimezoneOffset() * 60000;
    return new Date(now.getTime() - offset).toISOString().slice(0, 16);
  }
}
