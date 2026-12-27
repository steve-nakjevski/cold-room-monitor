import {
  afterNextRender,
  Component,
  computed,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { form, FormField, readonly, submit, validate } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Alarm } from '../data/alarm.model';
import { Auth } from '../data/auth';
import { Backend, ConfirmRefusal } from '../data/backend';
import { Icon } from '../shared/icon';

const longestNote = 500;
const refusals: Record<ConfirmRefusal, string> = {
  noteMissing: 'Write what you did before you confirm the alarm.',
  noteTooLong: `The note can be ${longestNote} characters at most.`,
  alreadyConfirmed: 'Somebody else has already confirmed this alarm. Your note is not saved.',
  notFound: 'This alarm is not there any more.',
};

/**
 * The note for one alarm. The typed text lives here and only the user closes the form. The
 * alarm may change while somebody types.
 */
@Component({
  selector: 'app-confirm-form',
  imports: [FormField, Icon, MatButton, MatError, MatFormField, MatInput],
  templateUrl: './confirm-form.html',
  styleUrl: './confirm-form.scss',
})
export class ConfirmForm {
  private readonly auth = inject(Auth);
  private readonly backend = inject(Backend);

  readonly alarm = input.required<Alarm>();
  readonly confirmed = output<Alarm>();
  /** The server knows more about this alarm than the list does. */
  readonly outdated = output();
  readonly closed = output();

  private readonly area = viewChild.required<ElementRef<HTMLTextAreaElement>>('area');
  private readonly typed = signal({ note: '' });
  private readonly note = computed(() => this.typed().note.trim());

  protected readonly longestNote = longestNote;
  protected readonly length = computed(() => this.note().length);
  protected readonly problem = signal('');
  protected readonly form = form(this.typed, (path) => {
    validate(path.note, () => {
      if (!this.note()) {
        return { kind: 'noteMissing', message: refusals.noteMissing };
      }
      return this.note().length > longestNote
        ? { kind: 'noteTooLong', message: refusals.noteTooLong }
        : undefined;
    });
    readonly(path.note, () => this.settled() !== null);
  });

  /** Set when the alarm was confirmed while this form was open. */
  protected readonly settled = computed(() => {
    const { confirmedAt, confirmedBy, note } = this.alarm();
    if (!confirmedAt || this.form().submitting()) {
      return null;
    }
    // The answer to the own confirmation can get lost on the way back.
    const own = confirmedBy === this.auth.session()?.email && note === this.note();
    return own
      ? { own, text: 'Your note is saved.' }
      : { own, text: `${confirmedBy} has already confirmed this alarm. Your note is not saved.` };
  });

  constructor() {
    afterNextRender(() => this.area().nativeElement.focus());
  }

  protected confirm(): void {
    if (this.form().submitting() || this.settled()) {
      return;
    }

    void submit(this.form, async () => {
      this.problem.set('');
      try {
        const result = await this.auth.whileLoggedIn(
          this.backend.confirmAlarm(this.alarm().id, this.note()),
        );
        if (result.ok) {
          this.confirmed.emit(result.alarm);
          return;
        }
        this.problem.set(refusals[result.reason]);
        if (result.reason === 'alreadyConfirmed') {
          this.outdated.emit();
        }
      } catch {
        this.problem.set('The server did not answer. Try again.');
      }
    });
  }
}
