export interface ApiErrorResponse {
  success: false;
  message: string;
  errors: string[];
  traceId?: string;
}
