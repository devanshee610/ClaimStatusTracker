import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CustomerTracking } from '../models/claim.models';
import { CustomerTracker } from './customer-tracker';

// A tracking response as the API would return it, with only what these tests need.
function tracking(overrides: Partial<CustomerTracking> = {}): CustomerTracking {
  return {
    claimNumber: 'CLM-1002',
    customerName: 'Marcus T.',
    status: 'UnderAssessment',
    title: 'Under assessment',
    description: 'We are reviewing your claim.',
    progressLabels: ['Received', 'Under assessment', 'Decision', 'Repair or payment', 'Closed'],
    currentProgressStep: 1,
    isClosed: false,
    note: null,
    lastUpdatedAt: '2026-12-04T08:00:00',
    timeline: [],
    ...overrides,
  };
}

const API = 'http://localhost:5080/api/track';

// document.hidden is read-only in browsers, so tests replace it with a value they control.
function setHidden(hidden: boolean): void {
  Object.defineProperty(document, 'hidden', { configurable: true, get: () => hidden });
  document.dispatchEvent(new Event('visibilitychange'));
}

describe('CustomerTracker', () => {
  let fixture: ComponentFixture<CustomerTracker>;
  let component: CustomerTracker;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-12-04T08:00:00Z'));

    TestBed.configureTestingModule({
      imports: [CustomerTracker],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    fixture = TestBed.createComponent(CustomerTracker);
    component = fixture.componentInstance;
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    // Destroy the component first. This stops its 60-second timer. Without it, a timer from one
    // test keeps firing and sends requests into the next test.
    fixture.destroy();
    setHidden(false);
    http.verify(); // fails if an unexpected request was made
    vi.useRealTimers();
  });

  // Helper: search for a claim and answer its first request.
  function openClaim(claimNumber: string, response: CustomerTracking): void {
    component.searchText.set(claimNumber);
    component.search();
    http.expectOne(`${API}/${claimNumber}`).flush(response);
  }

  it('upper-cases the typed claim number before searching', () => {
    component.searchText.set('  clm-1002 ');
    component.search();

    http.expectOne(`${API}/CLM-1002`).flush(tracking());
    expect(component.tracking()?.claimNumber).toBe('CLM-1002');
  });

  it('shows a message and makes no request when the input is empty', () => {
    component.searchText.set('   ');
    component.search();

    expect(component.errorMessage()).toContain('Enter your claim number');
  });

  it('refreshes every 60 seconds while the claim is open', () => {
    openClaim('CLM-1002', tracking());

    vi.advanceTimersByTime(60_000);
    http.expectOne(`${API}/CLM-1002`).flush(tracking({ currentProgressStep: 2 }));

    expect(component.tracking()?.currentProgressStep).toBe(2);
  });

  it('stops polling once the claim is closed', () => {
    openClaim('CLM-1001', tracking({ claimNumber: 'CLM-1001', status: 'Settled', isClosed: true, currentProgressStep: 4 }));

    vi.advanceTimersByTime(180_000); // three minutes: any request now would fail http.verify()
  });

  it('keeps the last good data and shows a message when a background refresh fails', () => {
    openClaim('CLM-1002', tracking());

    vi.advanceTimersByTime(60_000);
    http
      .expectOne(`${API}/CLM-1002`)
      .flush({ detail: 'Server error' }, { status: 500, statusText: 'Server Error' });

    expect(component.tracking()?.claimNumber).toBe('CLM-1002'); // still on screen
    expect(component.errorMessage()).toBe('Server error');
  });

  it('clears the previous claim when a new search fails', () => {
    openClaim('CLM-1002', tracking());

    component.searchText.set('CLM-9999');
    component.search();
    http
      .expectOne(`${API}/CLM-9999`)
      .flush({ detail: 'not found' }, { status: 404, statusText: 'Not Found' });

    expect(component.tracking()).toBeNull(); // never show one customer's claim under another search
    expect(component.errorMessage()).toContain('could not find that claim number');
  });

  it('pauses polling while the tab is hidden and refreshes once when it is shown again', () => {
    openClaim('CLM-1002', tracking());

    setHidden(true);
    vi.advanceTimersByTime(120_000); // hidden: no requests (http.verify in afterEach checks this)

    setHidden(false);
    http.expectOne(`${API}/CLM-1002`).flush(tracking({ currentProgressStep: 2 })); // immediate refresh on return
    expect(component.tracking()?.currentProgressStep).toBe(2);

    vi.advanceTimersByTime(60_000); // polling has restarted
    http.expectOne(`${API}/CLM-1002`).flush(tracking({ currentProgressStep: 2 }));
  });

  it('marks progress steps as done, current or to do from the server step number', () => {
    openClaim('CLM-1002', tracking({ currentProgressStep: 1 }));

    expect(component.stepState(0)).toBe('done');
    expect(component.stepState(1)).toBe('current');
    expect(component.stepState(2)).toBe('todo');
  });
});
