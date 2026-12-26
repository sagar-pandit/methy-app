import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RequestStatus } from './request-status';

function failure(status: number) {
  return new HttpErrorResponse({
    status,
    statusText: 'Internal detail',
    url: '/api/v1/secret',
    error: { title: 'SqlException at line 42', traceId: '00-abc' },
  });
}

describe('RequestStatus', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([])] }));

  async function show(inputs: { loading?: boolean; error?: Error; retryIn?: number } = {}) {
    const fixture = TestBed.createComponent(RequestStatus);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      element,
      announced: element.querySelector('[role="status"]')!.textContent!.trim(),
      button: element.querySelector('button'),
      link: element.querySelector('a'),
    };
  }

  it('keeps an empty live region when there is nothing to report', async () => {
    const state = await show();

    expect(state.announced).toBe('');
    expect(state.element.textContent?.trim()).toBe('');
    expect(state.button).toBeNull();
  });

  it('announces loading and shows a named indicator', async () => {
    const state = await show({ loading: true });

    expect(state.announced).toBe('Loading…');
    expect(state.element.querySelector('mat-progress-bar')?.getAttribute('aria-label')).toBe(
      'Loading',
    );
    expect(state.button).toBeNull();
  });

  it('shows loading instead of an earlier error while it tries again', async () => {
    const state = await show({ loading: true, error: failure(500) });

    expect(state.announced).toBe('Loading…');
    expect(state.button).toBeNull();
  });

  it.each([400, 404])('says not found for %i, with a way back to the list', async (status) => {
    const state = await show({ error: failure(status) });

    expect(state.announced).toContain('Not found');
    expect(state.link?.getAttribute('href')).toBe('/restaurants');
    expect(state.button).toBeNull();
  });

  it('says how long it will wait after too many requests', async () => {
    const state = await show({ error: failure(429), retryIn: 30 });

    expect(state.announced).toContain('Too many requests');
    expect(state.announced).toContain('try again by itself in 30 seconds');
    expect(state.button).toBeNull();
  });

  it('lets the visitor try again when it has stopped retrying by itself', async () => {
    const state = await show({ error: failure(429) });

    expect(state.announced).toContain('Too many requests');
    expect(state.announced).not.toContain('by itself');
    expect(state.button?.textContent?.trim()).toBe('Try again');
  });

  it.each([0, 500, 502, 504])('offers to try again after status %i', async (status) => {
    const state = await show({ error: failure(status) });
    const retry = vi.fn();
    state.fixture.componentInstance.retry.subscribe(retry);

    state.button!.click();

    expect(state.announced).toContain('Something went wrong');
    expect(retry).toHaveBeenCalledOnce();
  });

  it("keeps the keyboard's place when the button goes away", async () => {
    const state = await show({ error: failure(500) });
    state.button!.focus();

    state.button!.click();
    state.fixture.componentRef.setInput('loading', true);
    await state.fixture.whenStable();

    expect(document.activeElement).toBe(state.element);
  });

  it.each([404, 429, 500])('shows no technical details for %i', async (status) => {
    const state = await show({ error: failure(status) });

    expect(state.element.textContent).not.toMatch(/Internal|secret|Sql|00-abc|\d{3}/);
  });
});
