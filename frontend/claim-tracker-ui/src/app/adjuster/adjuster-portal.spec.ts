import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AdjusterClaim } from '../models/claim.models';
import { AdjusterPortal } from './adjuster-portal';

// A claim as the API would return it, with only what these tests need.
function claim(overrides: Partial<AdjusterClaim> = {}): AdjusterClaim {
  return {
    claimNumber: 'CLM-1002',
    customerName: 'Marcus T.',
    email: 'marcus.t@example.com',
    phone: null,
    emailOptIn: true,
    smsOptIn: false,
    status: 'UnderAssessment',
    version: 2,
    allowedNextStatuses: ['AwaitingDocuments', 'Approved', 'Rejected'],
    updatedAt: '2026-12-04T08:00:00',
    updatedBy: 'alice',
    history: [],
    notifications: [],
    ...overrides,
  };
}

describe('AdjusterPortal', () => {
  let component: AdjusterPortal;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [AdjusterPortal],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    component = TestBed.createComponent(AdjusterPortal).componentInstance;
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify()); // fails the test if an unexpected request was made

  it('requires a reason before a rejection can be saved', () => {
    component.claim.set(claim());
    component.selectStatus('Rejected');
    expect(component.canSave()).toBe(false);

    component.reason.set('Policy lapsed');
    expect(component.canSave()).toBe(true);
  });

  it('requires a documents-needed note before moving to Awaiting Documents', () => {
    component.claim.set(claim());
    component.selectStatus('AwaitingDocuments');
    expect(component.canSave()).toBe(false);

    component.reason.set('Repair estimate and photos');
    expect(component.canSave()).toBe(true);
  });

  it('does not require a reason for other statuses', () => {
    component.claim.set(claim());
    component.selectStatus('Approved');
    expect(component.canSave()).toBe(true);
  });

  it('sends the loaded version and the adjuster header when saving', () => {
    component.claim.set(claim());
    component.selectStatus('Approved');
    component.confirm();

    const req = http.expectOne('http://localhost:5080/api/claims/CLM-1002/status');
    expect(req.request.headers.get('X-Adjuster-Id')).toBe('alice');
    expect(req.request.body).toEqual({ newStatus: 'Approved', expectedVersion: 2, reason: null });

    req.flush(claim({ status: 'Approved', version: 3, allowedNextStatuses: ['RepairInProgress', 'Settled'] }));
    expect(component.claim()?.version).toBe(3);
    expect(component.successMessage()).toContain('Approved');
  });

  it('shows the latest claim and a conflict message on HTTP 409', () => {
    component.claim.set(claim());
    component.selectStatus('Rejected');
    component.reason.set('Duplicate');
    component.confirm();

    const latest = claim({ status: 'Approved', version: 3, allowedNextStatuses: ['RepairInProgress', 'Settled'] });
    http
      .expectOne('http://localhost:5080/api/claims/CLM-1002/status')
      .flush({ title: 'Conflict', latestClaim: latest }, { status: 409, statusText: 'Conflict' });

    expect(component.claim()?.status).toBe('Approved');
    expect(component.conflictMessage()).toContain('changed by someone else');
    expect(component.selectedStatus()).toBeNull(); // the adjuster must choose again
  });

  it('shows a friendly message when the claim is not found', () => {
    component.searchText.set('clm-9999');
    component.search();

    http
      .expectOne('http://localhost:5080/api/claims/CLM-9999')
      .flush({ detail: 'No claim with number CLM-9999 exists.' }, { status: 404, statusText: 'Not Found' });

    expect(component.claim()).toBeNull();
    expect(component.errorMessage()).toContain('CLM-9999');
  });

  it('turns "UnderAssessment" into readable text', () => {
    expect(component.label('UnderAssessment')).toBe('Under Assessment');
    expect(component.label('RepairInProgress')).toBe('Repair In Progress');
  });
});
