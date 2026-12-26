import { httpResource, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { retryOnce } from './retry-once';

@Component({ template: '' })
class Page {
  readonly url = signal('/first');
  readonly resource = httpResource<string>(() => this.url());
  readonly retryIn = retryOnce(this.resource);
}

describe('retryOnce', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => vi.useRealTimers());

  // Lets the resource take in a response and the effects react to it.
  async function settle(milliseconds = 0) {
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(milliseconds);
    TestBed.tick();
  }

  async function open() {
    const fixture = TestBed.createComponent(Page);
    await settle();
    return fixture;
  }

  async function limit(url: string, retryAfter?: string) {
    const headers: Record<string, string> = retryAfter ? { 'Retry-After': retryAfter } : {};
    http.expectOne(url).flush(null, { status: 429, statusText: 'Too Many Requests', headers });
    await settle();
  }

  async function succeed(url: string) {
    http.expectOne(url).flush('content');
    await settle();
  }

  it('waits as long as Retry-After says before trying again', async () => {
    const page = (await open()).componentInstance;
    await limit('/first', '30');
    expect(page.retryIn()).toBe(30);

    await settle(29_999);
    http.expectNone('/first');
    await settle(1);

    await succeed('/first');
    expect(page.resource.value()).toBe('content');
    expect(page.retryIn()).toBeUndefined();
  });

  it('waits a whole window when the answer does not say how long', async () => {
    const page = (await open()).componentInstance;

    await limit('/first');

    expect(page.retryIn()).toBe(60);
  });

  it('tries again only once', async () => {
    const page = (await open()).componentInstance;
    await limit('/first', '5');
    await settle(5_000);

    await limit('/first', '5');
    await settle(60_000);

    http.expectNone('/first');
    expect(page.retryIn()).toBeUndefined();
  });

  it('can try again after a success', async () => {
    const page = (await open()).componentInstance;
    await limit('/first', '5');
    await settle(5_000);
    await succeed('/first');

    page.url.set('/second');
    await settle();
    await limit('/second', '5');
    await settle(5_000);

    await succeed('/second');
    expect(page.resource.value()).toBe('content');
  });

  it('drops the wait when something else is asked for', async () => {
    const page = (await open()).componentInstance;
    await limit('/first', '5');

    page.url.set('/second');
    await settle();
    await succeed('/second');
    await settle(5_000);

    expect(http.match(() => true)).toHaveLength(0);
    expect(page.retryIn()).toBeUndefined();
  });

  it.each([404, 500])('leaves status %i to the visitor', async (status) => {
    const page = (await open()).componentInstance;

    http.expectOne('/first').flush(null, { status, statusText: 'Failed' });
    await settle(60_000);

    http.expectNone('/first');
    expect(page.retryIn()).toBeUndefined();
  });

  it('does not try again once the page is left', async () => {
    const fixture = await open();
    await limit('/first', '5');

    fixture.destroy();
    await settle(5_000);

    expect(http.match('/first')).toHaveLength(0);
  });
});
