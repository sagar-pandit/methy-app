import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NoAccessPage } from './no-access.page';

describe('NoAccessPage', () => {
  it('says the account has no access, and links to the restaurants', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });

    const fixture = TestBed.createComponent(NoAccessPage);
    await fixture.whenStable();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('h2')?.textContent).toBe('No access');
    expect(element.textContent).toContain('Your account does not have access to this page.');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/restaurants');
  });
});
