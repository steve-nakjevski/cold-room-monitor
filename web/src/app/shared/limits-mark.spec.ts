import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RoomState } from '../data/room.model';
import { LimitsMark, pointerPosition } from './limits-mark';

describe('pointerPosition', () => {
  it('puts the lowest allowed value at 30% and the highest at 70%, for every room', () => {
    expect(pointerPosition(-1, -1, 3)).toBe(30);
    expect(pointerPosition(3, -1, 3)).toBe(70);
    expect(pointerPosition(-27, -27, -21)).toBe(30);
    expect(pointerPosition(-21, -27, -21)).toBe(70);
  });

  it('puts the middle of the allowed range in the middle', () => {
    expect(pointerPosition(4, 2, 6)).toBe(50);
  });

  it('puts a warm reading right of the band and a cold one left of it', () => {
    expect(pointerPosition(4, -1, 3)).toBe(80);
    expect(pointerPosition(-2, -1, 3)).toBe(20);
  });

  it('keeps a reading far outside on the track', () => {
    expect(pointerPosition(40, -1, 3)).toBe(97);
    expect(pointerPosition(-40, -1, 3)).toBe(3);
  });
});

describe('LimitsMark', () => {
  async function mark(
    state: RoomState,
    temperature: number | null,
  ): Promise<ComponentFixture<LimitsMark>> {
    const fixture = TestBed.createComponent(LimitsMark);
    fixture.componentRef.setInput('lowest', -1);
    fixture.componentRef.setInput('highest', 3);
    fixture.componentRef.setInput('temperature', temperature);
    fixture.componentRef.setInput('state', state);
    await fixture.whenStable();
    return fixture;
  }

  it('prints the two limits under the band', async () => {
    const fixture = await mark('normal', 1);

    const limits = fixture.nativeElement.querySelector('.limits');
    expect(limits.textContent).toContain('\u22121.0');
    expect(limits.textContent).toContain('3.0');
  });

  it('leaves the limits out in the small version', async () => {
    const fixture = await mark('normal', 1);
    fixture.componentRef.setInput('small', true);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.limits')).toBeNull();
  });

  it.each<RoomState>(['normal', 'outsideLimits', 'alarm', 'noData'])(
    'gives the pointer the shape of the state %s',
    async (state) => {
      const fixture = await mark(state, 6.8);

      expect(fixture.nativeElement.getAttribute('data-state')).toBe(state);
      expect(fixture.nativeElement.querySelector('.pointer')).not.toBeNull();
    },
  );

  it('places the pointer by the reading', async () => {
    const fixture = await mark('normal', 1);

    expect(fixture.nativeElement.querySelector('.pointer').style.left).toBe('50%');
  });

  it('has no pointer for a room without a reading', async () => {
    const fixture = await mark('noData', null);

    expect(fixture.nativeElement.querySelector('.pointer')).toBeNull();
  });

  it('is hidden from screen readers, the same facts are in the text', async () => {
    const fixture = await mark('normal', 1);

    expect(fixture.nativeElement.getAttribute('aria-hidden')).toBe('true');
  });
});
