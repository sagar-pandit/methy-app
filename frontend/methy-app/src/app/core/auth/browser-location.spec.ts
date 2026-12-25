import { DOCUMENT } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { BrowserLocation } from './browser-location';

describe('BrowserLocation', () => {
  let location: BrowserLocation;
  let document: Document;

  beforeEach(() => {
    location = TestBed.inject(BrowserLocation);
    document = TestBed.inject(DOCUMENT);
  });

  it('reads one cookie by its name', () => {
    document.cookie = 'other=1';
    document.cookie = 'XSRF-TOKEN=abc-123';

    expect(location.cookie('XSRF-TOKEN')).toBe('abc-123');
    expect(location.cookie('XSRF')).toBeUndefined();
  });

  it('gives the path and query of the page', () => {
    expect(location.path()).toBe(window.location.pathname + window.location.search);
  });

  it('sends the fields as a form post', () => {
    const submit = vi
      .spyOn(HTMLFormElement.prototype, 'submit')
      .mockImplementation(() => undefined);

    location.submit('/auth/logout', { token: 'abc' });

    const form = document.querySelector<HTMLFormElement>('form[action="/auth/logout"]')!;
    expect(form.method).toBe('post');
    expect(form.querySelector<HTMLInputElement>('input[name="token"]')?.value).toBe('abc');
    expect(submit).toHaveBeenCalledOnce();
    form.remove();
    submit.mockRestore();
  });
});
