import { Injectable } from '@angular/core';
import { Observable, EMPTY, interval, switchMap, takeWhile, shareReplay, catchError } from 'rxjs';
import { ApiService } from './api.service';
import { environment } from '../../../environments/environment';

export interface JobStatus {
  jobId: string;
  state: 'Queued' | 'Processing' | 'Completed' | 'Failed';
  progress: number;
  totalChunks: number;
  processedChunks: number;
  createdAt: string;
  updatedAt: string;
  error?: string;
}

@Injectable({ providedIn: 'root' })
export class PollingService {
  constructor(private api: ApiService) {}

  pollJobStatus(jobId: string): Observable<JobStatus> {
    return interval(environment.pollingIntervalMs).pipe(
      switchMap(() =>
        this.api.get<JobStatus>(`reconciliation/${jobId}/status`).pipe(
          // Keep polling even if one request fails (e.g., transient backend timeout).
          catchError(() => EMPTY)
        )
      ),
      takeWhile(status => status.state !== 'Completed' && status.state !== 'Failed', true),
      shareReplay(1)
    );
  }
}
