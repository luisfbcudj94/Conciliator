export interface ApiResponse<T> {
  data: T;
  success: boolean;
  message?: string;
}

export interface PaginatedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface FileUploadResult {
  fileId: string;
  fileName: string;
  rowCount: number;
  columns: ColumnInfo[];
}

export interface ColumnInfo {
  name: string;
  detectedType: DataType;
  sampleValues: string[];
  nullCount: number;
}

export type DataType = 'string' | 'number' | 'date' | 'boolean';

export type MatchStatus = 'Exact' | 'Partial' | 'Unmatched';
export type MatchType = 'Exact' | 'Fuzzy' | 'Numeric' | 'Pattern';
export type TransformationType = 'Trim' | 'UpperCase' | 'LowerCase' | 'Replace' | 'Remove' | 'Regex';
export type JobState = 'Queued' | 'Processing' | 'Completed' | 'Failed';

export interface ReconciliationRule {
  id: string;
  name: string;
  sourceField: string;
  targetField: string;
  matchType: MatchType;
  tolerance?: number;
  transformations: TransformationConfig[];
  exclusions: ExclusionConfig[];
  priority: number;
  isActive: boolean;
}

export interface TransformationConfig {
  type: TransformationType;
  parameters?: Record<string, string>;
}

export interface ExclusionConfig {
  field: string;
  values: string[];
  pattern?: string;
}

export interface MatchResult {
  id: string;
  jobId: string;
  sourceRecordId: string;
  targetRecordId: string;
  status: MatchStatus;
  score: number;
  sourceRecord: Record<string, unknown>;
  targetRecord?: Record<string, unknown>;
  fieldMatches: FieldMatch[];
  appliedRules: string[];
}

export interface FieldMatch {
  fieldName: string;
  sourceValue: unknown;
  targetValue: unknown;
  isMatch: boolean;
  confidence: number;
  transformationApplied?: string;
}

export interface ReconciliationJob {
  id: string;
  sourceFileId: string;
  targetFileId: string;
  sourceFileName: string;
  targetFileName: string;
  state: JobState;
  progress: number;
  totalRecords: number;
  matchedCount: number;
  unmatchedCount: number;
  partialMatchCount: number;
  createdAt: string;
  completedAt?: string;
}

export interface ReconciliationSummary {
  jobId: string;
  totalSourceRecords: number;
  totalTargetRecords: number;
  exactMatches: number;
  partialMatches: number;
  unmatchedSource: number;
  unmatchedTarget: number;
  matchRate: number;
  processingTimeMs: number;
}

export interface ColumnMapping {
  sourceColumn: string;
  targetColumn: string;
  purpose: 'key' | 'compare';
}
