import { TestBed } from '@angular/core/testing';
import { Temperature } from './temperature';

describe('Temperature', () => {
  async function shown(value: number | null): Promise<string> {
    const fixture = TestBed.createComponent(Temperature);
    fixture.componentRef.setInput('value', value);
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).textContent.trim();
  }

  it('shows one decimal place and the unit', async () => {
    expect(await shown(6.8)).toBe('6.8°C');
    expect(await shown(4)).toBe('4.0°C');
  });

  it('shows a real minus sign below zero', async () => {
    expect(await shown(-20.5)).toBe('−20.5°C');
  });

  it('says so when the room has no reading yet', async () => {
    expect(await shown(null)).toBe('No reading yet');
  });
});
