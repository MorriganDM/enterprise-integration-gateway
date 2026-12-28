import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { WorkspaceHeaderComponent } from '../workspace-header.component';
import { operations, sections } from './chapters';
import { TopologyComponent } from './topology.component';

@Component({
  selector: 'eig-explorer',
  imports: [TopologyComponent, WorkspaceHeaderComponent],
  templateUrl: './explorer.component.html',
  styleUrl: './explorer.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(window:keydown)': 'onKey($event)',
    '(document:fullscreenchange)': 'onFullscreenChange()',
    '(document:visibilitychange)': 'onVisibility()',
    '[class.paused]': 'paused() || hovering() || hidden() || notesOpen()',
  },
})
export class ExplorerComponent {
  protected readonly sections = sections;
  protected readonly section = signal(0);
  protected readonly index = signal(0);
  protected readonly step = computed(() => String(this.index() + 1).padStart(2, '0') + ' / ' + operations.length);
  protected readonly operation = computed(() => operations[this.index()]);
  protected readonly paused = signal(false);
  protected readonly hovering = signal(false);
  protected readonly hidden = signal(document.hidden);
  protected readonly notesOpen = signal(false);
  protected readonly fullscreen = signal(false);
  protected readonly message = signal('');

  protected onVisibility(): void {
    this.hidden.set(document.hidden);
  }

  protected select(index: number): void {
    if (!sections[index] || this.section() === index) return;
    this.index.set(0);
    this.paused.set(false);
    this.hovering.set(false);
    this.section.set(index);
  }

  protected advance(direction: number): void {
    this.index.update(index => (index + direction + operations.length) % operations.length);
    this.paused.set(false);
  }

  protected toggle(): void {
    this.paused.update(value => !value);
  }

  protected onFullscreenChange(): void {
    this.fullscreen.set(!!document.fullscreenElement);
  }

  protected async toggleFullscreen(): Promise<void> {
    this.message.set('');
    try {
      if (document.fullscreenElement) await document.exitFullscreen();
      else await document.documentElement.requestFullscreen();
    } catch {
      this.message.set('Fullscreen is unavailable in this browser.');
    }
  }

  protected onKey(event: KeyboardEvent): void {
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey || document.querySelector('dialog[open]')) return;
    switch (event.key) {
      case 'ArrowRight':
      case 'PageDown': this.select(this.section() + 1); break;
      case 'ArrowLeft':
      case 'PageUp': this.select(this.section() - 1); break;
      case 'ArrowDown':
      case 'ArrowUp':
        if (this.section() !== 1) return;
        this.advance(event.key === 'ArrowDown' ? 1 : -1);
        break;
      case ' ':
        if (this.section() !== 1 || (event.target instanceof HTMLElement && event.target.closest('button, a'))) return;
        this.toggle();
        break;
      case 'f': void this.toggleFullscreen(); break;
      default:
        if (!/^[1-4]$/.test(event.key)) return;
        this.select(Number(event.key) - 1);
    }
    event.preventDefault();
  }
}
