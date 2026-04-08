import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-file-dropzone',
  standalone: true,
  template: `
    <div
      class="dropzone"
      [class.drag-over]="isDragOver"
      [class.has-file]="file() !== null"
      (dragover)="onDragOver($event)"
      (dragleave)="isDragOver = false"
      (drop)="onDrop($event)"
      (click)="fileInput.click()"
    >
      @if (file(); as f) {
        <div class="d-flex align-items-center justify-content-center gap-3">
          <i class="bi bi-file-earmark-check fs-2 text-success"></i>
          <div class="text-start">
            <div class="fw-semibold">{{ f.name }}</div>
            <small class="text-muted">{{ formatSize(f.size) }}</small>
          </div>
          <button class="btn btn-sm btn-outline-danger ms-3" (click)="removeFile($event)">
            <i class="bi bi-x-lg"></i>
          </button>
        </div>
      } @else {
        <i class="bi bi-cloud-arrow-up fs-1 text-muted mb-2 d-block"></i>
        <p class="mb-1 fw-medium">{{ label() }}</p>
        <small class="text-muted">Drag & drop or click to select (.csv, .xlsx)</small>
      }
      <input
        #fileInput
        type="file"
        class="d-none"
        [accept]="acceptTypes()"
        (change)="onFileSelected($event)"
      />
    </div>
  `,
})
export class FileDropzoneComponent {
  label = input('Drop your file here');
  acceptTypes = input('.csv,.xlsx,.xls');
  file = input<File | null>(null);
  fileSelected = output<File>();

  isDragOver = false;

  onDragOver(event: DragEvent): void {
    event.preventDefault();
    event.stopPropagation();
    this.isDragOver = true;
  }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    event.stopPropagation();
    this.isDragOver = false;

    const files = event.dataTransfer?.files;
    if (files && files.length > 0) {
      this.fileSelected.emit(files[0]);
    }
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.fileSelected.emit(input.files[0]);
      input.value = '';
    }
  }

  removeFile(event: Event): void {
    event.stopPropagation();
    this.fileSelected.emit(undefined as unknown as File);
  }

  formatSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1048576) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / 1048576).toFixed(1)} MB`;
  }
}
