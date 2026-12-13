import { ApiError, fieldErrorsFor } from './api-error.model';

function error(fieldErrors: Record<string, readonly string[]>): ApiError {
  return {
    status: 400,
    code: null,
    title: 'One or more validation errors occurred.',
    detail: null,
    fieldErrors,
    traceId: null,
    retryAfterSeconds: null,
    isNetworkError: false
  };
}

describe('fieldErrorsFor', () => {
  it('matches field names case-insensitively and as the end of a JSON path', () => {
    const apiError = error({
      EstimatedLiability: ['Too many decimals.'],
      '$.estimatedLiability': ['Not a number.'],
      RowVersion: ['Required.']
    });

    expect(fieldErrorsFor(apiError, 'estimatedLiability')).toEqual(['Too many decimals.', 'Not a number.']);
    expect(fieldErrorsFor(apiError, 'reason')).toEqual([]);
    expect(fieldErrorsFor(null, 'reason')).toEqual([]);
  });
});
