/**
 * Error codes the backend sends in the ProblemDetails `code` extension, spelled exactly as the backend does.
 * `400` validation problems carry no code; their details are in `ApiError.fieldErrors`.
 */
export enum ApiErrorCode {
  ClaimNotFound = 'ClaimNotFound',
  InvalidStatusTransition = 'InvalidStatusTransition',
  ConcurrencyConflict = 'ConcurrencyConflict',
  AssessmentNotAllowed = 'AssessmentNotAllowed',
  FinancialAssessmentRequired = 'FinancialAssessmentRequired',
  ApprovalAmountExceedsLimit = 'ApprovalAmountExceedsLimit',
  PaymentNotAllowed = 'PaymentNotAllowed',
  PaymentLimitExceeded = 'PaymentLimitExceeded',
  IdempotencyKeyReused = 'IdempotencyKeyReused',
  PaymentNotFound = 'PaymentNotFound',
  InvalidPaymentStatusTransition = 'InvalidPaymentStatusTransition',
  DocumentNotFound = 'DocumentNotFound',
  DocumentFileMissing = 'DocumentFileMissing',
  TransientDatabaseError = 'TransientDatabaseError',
  DatabaseUnavailable = 'DatabaseUnavailable',
  DuplicateRecord = 'DuplicateRecord',
  UnexpectedError = 'UnexpectedError'
}
