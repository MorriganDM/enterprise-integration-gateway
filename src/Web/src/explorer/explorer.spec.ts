import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { ExplorerComponent } from './explorer.component';

describe('Architecture Explorer without HTTP providers', () => {
  let fixture: ComponentFixture<ExplorerComponent>;
  let root: HTMLElement;

  function click(label: string): void {
    const button = Array.from(root.querySelectorAll('button')).find(
      element => (element.getAttribute('aria-label') ?? element.textContent.trim()) === label,
    );
    expect(button, label).toBeDefined();
    button!.click();
    fixture.detectChanges();
  }

  function key(key: string): void {
    window.dispatchEvent(new KeyboardEvent('keydown', { key }));
    fixture.detectChanges();
  }

  beforeEach(() => {
    fixture = TestBed.createComponent(ExplorerComponent);
    fixture.detectChanges();
    root = fixture.nativeElement;
  });

  afterEach(() => {
    fixture.destroy();
  });

  it('navigates four independent screens with controls confined to the flow', () => {
    const sections = Array.from(root.querySelectorAll('.sections button'), button => button.textContent.trim());
    expect(sections).toEqual(['The Problem', 'The Solution Flow', 'Agentic Development', 'Results & Next Steps']);
    for (const [index, label] of sections.entries()) {
      click(label);
      expect(root.querySelectorAll('main section')).toHaveLength(1);
      expect(root.querySelectorAll('.transport')).toHaveLength(index === 1 ? 1 : 0);
    }
    expect(root.textContent).toContain('deferred');
    key('ArrowLeft');
    expect(root.querySelector('.pipeline')?.textContent).toContain('Isolated Git worktrees');
    key('1');
    expect(root.querySelector('h1')?.textContent).toBe('Modernize without replacing the legacy ERP.');
  });

  it('advances only after the interval, preserves all nodes and loops through 201 and 200', () => {
    key('2');
    const nodes = Array.from(root.querySelectorAll('.node'));
    expect(nodes).toHaveLength(4);
    const links = ['rest', 'sql', 'soap', 'soap', 'sql', 'rest', 'rest', 'sql', 'sql', 'rest'];
    links.forEach((link, index) => {
      expect(root.querySelector('.mode')?.textContent).toContain('Step ' + String(index + 1).padStart(2, '0') + ' / 10');
      expect(root.querySelector('.link.live')?.classList.contains(link)).toBe(true);
      expect(root.querySelectorAll('.link.live')).toHaveLength(1);
      expect(root.querySelectorAll('.node')).toHaveLength(4);
      nodes.forEach(node => expect(root.contains(node)).toBe(true));
      if (index === 2) expect(root.querySelector('.readout')?.textContent).toContain('GetOrderByExternalId');
      if (index === 5) expect(root.querySelector('h1')?.textContent).toContain('HTTP 201 Created');
      if (index >= 6) expect(root.querySelector('.soap.bypass')).toBeTruthy();
      if (index === 8) expect(root.querySelector('.sql.reverse')).toBeTruthy();
      if (index === 9) expect(root.querySelector('h1')?.textContent).toContain('HTTP 200 OK');
      root.querySelector('.remaining')!.dispatchEvent(new Event('animationend'));
      fixture.detectChanges();
    });
    expect(root.querySelector('.readout')?.textContent).toContain('Import an order');
  });

  it('distinguishes manual pause from pointer hover and restarts on manual navigation', () => {
    key('2');
    const readout = root.querySelector('.readout')!;
    readout.dispatchEvent(new PointerEvent('pointerenter', { pointerType: 'mouse' }));
    fixture.detectChanges();
    expect(root.classList.contains('paused')).toBe(true);
    click('Pause');
    readout.dispatchEvent(new PointerEvent('pointerleave'));
    fixture.detectChanges();
    expect(root.classList.contains('paused')).toBe(true);
    click('Resume');
    expect(root.classList.contains('paused')).toBe(false);
    const bar = root.querySelector('.remaining');
    click('Pause');
    click('Previous operation');
    expect(root.querySelector('.remaining')).not.toBe(bar);
    expect(root.classList.contains('paused')).toBe(false);
    expect(root.querySelector('h1')?.textContent).toContain('200 OK');
    key('ArrowDown');
    expect(root.querySelector('h1')?.textContent).toContain('Import an order');
    key('ArrowRight');
    expect(root.querySelector('.remaining')).toBeNull();
    key('ArrowLeft');
    expect(root.querySelector('h1')?.textContent).toContain('Import an order');
  });
});
