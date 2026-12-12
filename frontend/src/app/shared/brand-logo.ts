import { Component, input } from '@angular/core';

export const BRAND_NAME = 'Norte';
export const BRAND_TAGLINE = 'Finanças pessoais';

@Component({
  selector: 'app-brand-logo',
  template: `
    <span class="brand-inline" [class.brand-lg]="size() === 'lg'">
      <span class="brand-mark" aria-hidden="true">
        <svg viewBox="0 0 32 32" fill="none">
          <rect x="7.5" y="15" width="7" height="9.5" rx="2.5" fill="currentColor" fill-opacity="0.5" />
          <rect x="17.5" y="7.5" width="7" height="17" rx="2.5" fill="currentColor" />
        </svg>
      </span>
      @if (showName()) {
        <span class="brand-name">{{ brandName }}</span>
      }
    </span>
  `,
})
export class BrandLogoComponent {
  readonly brandName = BRAND_NAME;
  readonly showName = input(true);
  readonly size = input<'sm' | 'md' | 'lg'>('md');
}
