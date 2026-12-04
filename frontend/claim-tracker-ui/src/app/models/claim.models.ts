// TypeScript shapes for the JSON the API sends and receives.
// They mirror the C# DTOs (AdjusterClaimResponse, UpdateStatusRequest). The browser does not
// check them at runtime; they exist so the editor catches wrong field names while we type.
// Status values are plain strings such as "UnderAssessment", because the API sends enum names as text.

export interface AdjusterClaim {
  claimNumber: string;
  customerName: string;
  email: string | null;
  phone: string | null;
  emailOptIn: boolean;
  smsOptIn: boolean;
  status: string;
  version: number;
  allowedNextStatuses: string[];
  updatedAt: string;
  updatedBy: string | null;
  history: HistoryItem[];
  notifications: NotificationItem[];
}

export interface HistoryItem {
  fromStatus: string | null;
  toStatus: string;
  changedBy: string;
  changedAt: string;
  reason: string | null;
  claimVersion: number;
}

export interface NotificationItem {
  id: number;
  channel: string;
  templateName: string;
  status: string; // Pending, Processing, Sent or Failed
  failureReason: string | null;
  lastError: string | null;
  attemptCount: number;
  createdAt: string;
  sentAt: string | null;
}

// Response of GET /api/track/{claimNumber}. Mirrors CustomerTrackingResponse in C#.
// Smaller than AdjusterClaim on purpose: no email, phone, version or internal notes.
export interface CustomerTracking {
  claimNumber: string;
  customerName: string;
  status: string;
  title: string;
  description: string;
  progressLabels: string[];
  currentProgressStep: number;
  isClosed: boolean;
  note: string | null;
  lastUpdatedAt: string;
  timeline: TimelineItem[];
}

export interface TimelineItem {
  title: string;
  changedAt: string;
  note: string | null;
}

// Body of POST /api/claims/{claimNumber}/status
export interface UpdateStatusRequest {
  newStatus: string;
  expectedVersion: number;
  reason: string | null;
}

// Error body the API returns (ProblemDetails). On HTTP 409 it also carries the latest claim.
export interface ApiProblem {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>; // present on automatic 400 validation errors
  latestClaim?: AdjusterClaim;
}
