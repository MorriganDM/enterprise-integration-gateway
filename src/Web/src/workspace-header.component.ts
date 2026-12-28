import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'eig-workspace-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header class="masthead">
      <div class="bar wrap">
        <div class="brand">
          <svg viewBox="0 0 36 36" aria-hidden="true"><path d="M2 10 18 2l16 8-16 8zM2 18l16 8 16-8M2 26l16 8 16-8"/></svg>
          <span>Enterprise Integration Gateway</span>
        </div>
        <nav aria-label="Application">
          <a href="/" [attr.aria-current]="explorer() ? null : 'page'">Orders</a>
          <a href="/architecture" [attr.aria-current]="explorer() ? 'page' : null">Architecture Explorer</a>
        </nav>
        <ng-content />
      </div>
    </header>
  `,
})
export class WorkspaceHeaderComponent {
  readonly explorer = input(false);
}
