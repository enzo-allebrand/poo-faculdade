import { Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { extractErrorMessage } from '../../core/format.utils';
import { Categoria, TipoCategoria } from '../../models/financeiro.models';
import { FinanceiroService } from '../../services/financeiro.service';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog';

@Component({
  selector: 'app-categorias',
  imports: [FormsModule, RouterLink, ConfirmDialogComponent],
  templateUrl: './categorias.html',
})
export class CategoriasPage implements OnInit {
  private readonly financeiroService = inject(FinanceiroService);

  readonly categorias = signal<Categoria[]>([]);
  readonly filtroTipo = signal<'ALL' | TipoCategoria>('ALL');
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly deleting = signal(false);
  readonly error = signal('');
  readonly feedback = signal('');
  readonly editandoId = signal<number | null>(null);
  readonly formOpen = signal(false);
  readonly categoriaParaExcluir = signal<Categoria | null>(null);

  readonly categoriasFiltradas = computed(() => {
    const filtro = this.filtroTipo();
    if (filtro === 'ALL') return this.categorias();
    return this.categorias().filter((c) => c.tipo === filtro);
  });

  readonly mensagemExclusao = computed(() => {
    const cat = this.categoriaParaExcluir();
    if (!cat) return '';
    return `Deseja excluir a categoria "${cat.descricao}"? Categorias vinculadas a lançamentos não podem ser removidas.`;
  });

  descricao = '';
  tipo: TipoCategoria = 'A';

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.formOpen() && !this.saving()) {
      this.fecharFormulario();
    }
  }

  ngOnInit(): void {
    this.carregar();
  }

  abrirNova(): void {
    this.limparFormulario();
    this.error.set('');
    this.formOpen.set(true);
  }

  fecharFormulario(): void {
    this.formOpen.set(false);
    this.limparFormulario();
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget && !this.saving()) {
      this.fecharFormulario();
    }
  }

  totalPorTipo(tipo: TipoCategoria): number {
    return this.categorias().filter((c) => c.tipo === tipo).length;
  }

  carregar(): void {
    this.loading.set(true);
    this.financeiroService.listarCategorias().subscribe({
      next: (lista) => {
        this.categorias.set(lista);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err, 'Erro ao carregar categorias.'));
        this.loading.set(false);
      },
    });
  }

  salvar(): void {
    const nome = this.descricao.trim();
    if (!nome) {
      this.error.set('Informe a descrição da categoria.');
      return;
    }

    this.error.set('');
    this.feedback.set('');
    this.saving.set(true);

    const payload = {
      descricao: nome,
      tipo: this.tipo,
    };

    const id = this.editandoId();
    const request$ = id
      ? this.financeiroService.atualizarCategoria(id, payload)
      : this.financeiroService.criarCategoria(payload);

    request$.subscribe({
      next: () => {
        this.saving.set(false);
        this.feedback.set(id ? 'Categoria atualizada com sucesso.' : 'Categoria cadastrada com sucesso.');
        this.fecharFormulario();
        this.carregar();
      },
      error: (err) => {
        this.saving.set(false);
        this.error.set(extractErrorMessage(err, 'Não foi possível salvar a categoria.'));
      },
    });
  }

  editar(cat: Categoria): void {
    this.editandoId.set(cat.id);
    this.descricao = cat.descricao;
    this.tipo = cat.tipo || 'A';
    this.error.set('');
    this.feedback.set('');
    this.formOpen.set(true);
  }

  solicitarExclusao(cat: Categoria): void {
    this.categoriaParaExcluir.set(cat);
  }

  cancelarExclusao(): void {
    this.categoriaParaExcluir.set(null);
  }

  confirmarExclusao(): void {
    const cat = this.categoriaParaExcluir();
    if (!cat) return;

    this.deleting.set(true);
    this.error.set('');
    this.feedback.set('');
    this.financeiroService.excluirCategoria(cat.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.categoriaParaExcluir.set(null);
        if (this.editandoId() === cat.id) {
          this.fecharFormulario();
        }
        this.feedback.set('Categoria excluída com sucesso.');
        this.carregar();
      },
      error: (err) => {
        this.deleting.set(false);
        this.categoriaParaExcluir.set(null);
        this.error.set(extractErrorMessage(err, 'Não foi possível excluir a categoria.'));
      },
    });
  }

  limparFormulario(): void {
    this.editandoId.set(null);
    this.descricao = '';
    this.tipo = 'A';
  }

  rotuloTipo(tipo: string): string {
    if (tipo === 'R') return 'Receita';
    if (tipo === 'D') return 'Despesa';
    return 'Ambos';
  }
}
