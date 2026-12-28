import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Flow } from './chapters';

@Component({
  selector: 'eig-topology',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './topology.component.html',
  styleUrl: './topology.component.css',
  host: { '[class.intro]': 'intro()' },
})
export class TopologyComponent {
  readonly intro = input(false);
  readonly flow = input<Flow>();
  readonly existing = input(false);
}
