import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { LoadingTracker, loadingInterceptor } from './loading';

describe('loadingInterceptor', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([loadingInterceptor])), provideHttpClientTesting()],
    });
    return {
      http: TestBed.inject(HttpClient),
      backend: TestBed.inject(HttpTestingController),
      tracker: TestBed.inject(LoadingTracker),
    };
  }

  it('is loading while any request runs', () => {
    const { http, backend, tracker } = setup();

    http.get('/a').subscribe();
    http.get('/b').subscribe({ error: () => undefined });
    expect(tracker.loading()).toBe(true);

    backend.expectOne('/a').flush({});
    expect(tracker.loading()).toBe(true);
    backend.expectOne('/b').flush(null, { status: 500, statusText: 'Error' });
    expect(tracker.loading()).toBe(false);
  });

  it('stops when a request is cancelled', () => {
    const { http, tracker } = setup();

    http.get('/slow').subscribe().unsubscribe();

    expect(tracker.loading()).toBe(false);
  });
});
