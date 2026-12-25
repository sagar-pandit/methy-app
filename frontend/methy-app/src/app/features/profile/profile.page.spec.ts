import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ProfilePage } from './profile.page';

describe('ProfilePage', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  function open() {
    const fixture = TestBed.createComponent(ProfilePage);
    TestBed.tick();
    const request = http.expectOne('/api/v1/me');
    return { fixture, request, element: fixture.nativeElement as HTMLElement };
  }

  it('says that it is loading', () => {
    const { fixture, element } = open();
    fixture.detectChanges();

    expect(element.querySelector('h2')?.textContent).toBe('Account');
    expect(element.querySelector('[role="status"]')?.textContent).toContain('Loading');
  });

  it('shows the name, email address and roles', async () => {
    const { fixture, request, element } = open();

    request.flush({ name: 'Asha Rao', email: 'multi@methy.local', roles: ['customer', 'driver'] });
    await fixture.whenStable();

    const values = Array.from(element.querySelectorAll('dd'), (value) => value.textContent?.trim());
    expect(values).toEqual(['Asha Rao', 'multi@methy.local', 'customer, driver']);
  });

  it('says when the details cannot be loaded, and offers to try again', async () => {
    const { fixture, request, element } = open();

    request.flush(null, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent).toContain('Something went wrong');
    expect(element.querySelector('button')?.textContent?.trim()).toBe('Try again');
  });
});
