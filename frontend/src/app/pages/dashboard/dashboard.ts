import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { extractErrorMessage, formatCurrencyBRL } from '../../core/format.utils';
import { DashboardResumo } from '../../models/financeiro.models';
import { FinanceiroService } from '../../services/financeiro.service';

const HIDE_VALUES_KEY = 'norte_hide_values';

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
  readonly ocultarValores = signal(this.lerPreferenciaOcultar());
  readonly formatBRL = formatCurrencyBRL;

  readonly percentualReceitas = computed(() => {
    const data = this.resumo();
    if (!data) return 0;
    const total = Number(data.totalReceitas) + Number(data.totalDespesas);
    if (total <= 0) return 0;
    return (Number(data.totalReceitas) / total) * 100;
  });

  ngOnInit(): void {
    this.carregar();
  }

  alternarOcultarValores(): void {
    const proximo = !this.ocultarValores();
    this.ocultarValores.set(proximo);
    try {
      localStorage.setItem(HIDE_VALUES_KEY, proximo ? '1' : '0');
    } catch {
      // Ignore storage restrictions
    }
  }

  valorVisivel(valor: number): string {
    return this.ocultarValores() ? 'R$ •••••' : this.formatBRL(valor);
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

  private lerPreferenciaOcultar(): boolean {
    try {
      return localStorage.getItem(HIDE_VALUES_KEY) === '1';
    } catch {
      return false;
    }
  }
}
