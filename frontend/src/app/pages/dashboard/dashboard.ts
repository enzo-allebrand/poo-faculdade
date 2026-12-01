import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { extractErrorMessage, formatCurrencyBRL } from '../../core/format.utils';
import { DashboardResumo } from '../../models/financeiro.models';
import { FinanceiroService } from '../../services/financeiro.service';

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, DatePipe],
  templateUrl: './dashboard.html',
})
export class DashboardPage implements OnInit {
  private readonly financeiroService = inject(FinanceiroService);

  readonly resumo = signal<DashboardResumo | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly formatBRL = formatCurrencyBRL;

  readonly resultadoLiquido = computed(() => {
    const data = this.resumo();
    if (!data) return 0;
    return Number(data.totalReceitas) - Number(data.totalDespesas);
  });

  readonly percentualReceitas = computed(() => {
    const data = this.resumo();
    if (!data) return 0;
    const total = Number(data.totalReceitas) + Number(data.totalDespesas);
    if (total <= 0) return 0;
    return (Number(data.totalReceitas) / total) * 100;
  });

  readonly totalPositivoContas = computed(() => {
    const data = this.resumo();
    if (!data) return 0;
    return data.contas
      .filter((c) => c.saldoAtual > 0)
      .reduce((acc, c) => acc + Number(c.saldoAtual), 0);
  });

  ngOnInit(): void {
    this.carregar();
  }

  carregar(): void {
    this.loading.set(true);
    this.error.set('');
    this.financeiroService.getDashboard().subscribe({
      next: (data) => {
        this.resumo.set(data);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err, 'Erro ao carregar o resumo financeiro.'));
        this.loading.set(false);
      },
    });
  }

  participacaoConta(saldoAtual: number): string {
    const total = this.totalPositivoContas();
    if (saldoAtual < 0) return 'Saldo negativo';
    if (total <= 0) return 'Sem saldo positivo';
    const pct = (saldoAtual / total) * 100;
    return `${pct.toFixed(0)}% do saldo positivo`;
  }
}
