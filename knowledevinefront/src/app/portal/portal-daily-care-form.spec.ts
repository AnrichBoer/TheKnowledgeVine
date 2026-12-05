import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { copyCare } from './portal-daily-care';
import { PortalDailyCareForm } from './portal-daily-care-form';

describe('Daily communication checklist', () => {
  beforeEach(async () => { await TestBed.configureTestingModule({ imports:[PortalDailyCareForm], providers:[provideZonelessChangeDetection()] }).compileComponents(); });
  function render() {
    const f = TestBed.createComponent(PortalDailyCareForm); let value = copyCare();
    f.componentRef.setInput('value',value);
    f.componentInstance.changed.subscribe(v => { value=v; f.componentRef.setInput('value',v); }); f.detectChanges();
    const click = (name:string) => {
      const label = [...f.nativeElement.querySelectorAll('label')].find((l:any)=>l.textContent.trim()===name) as HTMLLabelElement;
      label.querySelector('input')!.click(); f.detectChanges();
    };
    return { f, click, value:()=>value };
  }
  it('starts observations unselected and meals/nap explicitly not recorded', () => {
    const {f,value}=render();
    expect(f.nativeElement.querySelectorAll('input[type=checkbox]:checked').length).toBe(0);
    expect(f.nativeElement.querySelectorAll('input[type=radio]:checked').length).toBe(4);
    expect(value()).toEqual(copyCare());
  });
  it('supports multiple independent potty/mood checks, including a zero visit count', () => {
    const {f,click,value}=render(); click('Dry'); click('Wet'); click('Happy'); click('Calm');
    expect(value().potty).toEqual(['dry','wet']); expect(value().moods).toEqual(['happy','calm']);
    const count=f.nativeElement.querySelector('input[type=number]');count.value='0';count.dispatchEvent(new Event('input'));f.detectChanges();
    expect(value().changesVisits).toBe(0); click('Dry'); expect(value().potty).toEqual(['wet']);
  });
  it('keeps meal answers mutually exclusive without changing other meals', () => {
    const {f,value}=render();
    for (const label of ['Breakfast: All','Breakfast: Some']) { f.nativeElement.querySelector(`input[aria-label="${label}"]`).click();f.detectChanges(); }
    expect(value().breakfast).toBe('some');expect(value().snack).toBeNull();
    expect(f.nativeElement.querySelectorAll('input[name="care-breakfast"]:checked').length).toBe(1);
    f.nativeElement.querySelector('input[aria-label="Breakfast: Not recorded"]').click();f.detectChanges();expect(value().breakfast).toBeNull();
  });
  it('clears hidden Other text and nap times when those options are removed', () => {
    const {f,click,value}=render();click('Other');
    f.componentInstance.patch('moodOther','Excited');f.detectChanges();click('Other');expect(value().moodOther).toBe('');
    click('Slept'); f.componentInstance.patch('napStart','12:00'); f.detectChanges();f.componentInstance.patch('napEnd','13:00');f.detectChanges();
    click('No nap');expect(value().napStart).toBeNull();expect(value().napEnd).toBeNull();
    expect(f.nativeElement.querySelector('input[type=time]')).toBeNull();
  });
  it('disables every observation control during a save or access loss', () => {
    const {f,click,value}=render();f.componentRef.setInput('disabled',true);f.detectChanges();click('Happy');
    expect(value().moods).toEqual([]);
    expect([...f.nativeElement.querySelectorAll('input')].every((x:any)=>x.matches(':disabled'))).toBeTrue();
  });
});
