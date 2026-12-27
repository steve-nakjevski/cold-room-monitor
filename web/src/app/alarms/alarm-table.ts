import { Component, computed, input, output } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { Alarm, AlarmType } from '../data/alarm.model';
import { dayAndTime } from '../shared/format';
import { Icon } from '../shared/icon';
import { ConfirmForm } from './confirm-form';

const typeWords: Record<AlarmType, string> = { temperature: 'Temperature', noData: 'No data' };

/** One list of alarms. On a narrow screen the styles turn each row into a card. */
@Component({
  selector: 'app-alarm-table',
  imports: [ConfirmForm, Icon, MatButton, RouterLink],
  templateUrl: './alarm-table.html',
  styleUrl: './alarm-table.scss',
})
export class AlarmTable {
  readonly label = input.required<string>();
  readonly alarms = input.required<Alarm[]>();
  readonly now = input.required<Date>();
  /** The alarms whose form is open. */
  readonly confirming = input<Alarm[]>([]);

  readonly started = output<Alarm>();
  readonly confirmed = output<Alarm>();
  readonly outdated = output();
  readonly closed = output<Alarm>();

  protected readonly rows = computed(() => {
    const now = this.now();
    const open = new Set(this.confirming().map((alarm) => alarm.id));
    return this.alarms().map((alarm) => ({
      alarm,
      type: typeWords[alarm.type],
      started: dayAndTime(alarm.startedAt, now),
      ended: alarm.endedAt && dayAndTime(alarm.endedAt, now),
      confirmed: alarm.confirmedAt && dayAndTime(alarm.confirmedAt, now),
      formOpen: open.has(alarm.id),
    }));
  });
}
