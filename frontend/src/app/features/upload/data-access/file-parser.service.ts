import { Injectable } from '@angular/core';
import * as XLSX from 'xlsx';

export interface ParsedFileData {
  headers: string[];
  rows: Record<string, unknown>[];
  totalRows: number;
}

@Injectable({ providedIn: 'root' })
export class FileParserService {
  async parseFile(file: File, maxPreviewRows = 500): Promise<ParsedFileData> {
    const extension = this.getFileExtension(file.name);

    if (extension === 'csv') {
      return this.parseCsvPreview(file, maxPreviewRows);
    }

    return this.parseSpreadsheetPreview(file, maxPreviewRows);
  }

  private getFileExtension(fileName: string): string {
    const dotIndex = fileName.lastIndexOf('.');
    if (dotIndex < 0) {
      return '';
    }

    return fileName.slice(dotIndex + 1).toLowerCase();
  }

  private parseSpreadsheetPreview(file: File, maxPreviewRows: number): Promise<ParsedFileData> {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onerror = () => reject(new Error('Failed to read file'));
      reader.onload = (e) => {
        try {
          const data = new Uint8Array(e.target?.result as ArrayBuffer);
          const workbook = XLSX.read(data, { type: 'array' });
          const sheetName = workbook.SheetNames[0];

          if (!sheetName) {
            resolve({ headers: [], rows: [], totalRows: 0 });
            return;
          }

          const worksheet = workbook.Sheets[sheetName];
          const reference = worksheet?.['!ref'];

          if (!reference) {
            resolve({ headers: [], rows: [], totalRows: 0 });
            return;
          }

          const range = XLSX.utils.decode_range(reference);
          const columnCount = Math.max(0, range.e.c - range.s.c + 1);
          const totalRows = Math.max(0, range.e.r - range.s.r);

          const previewEndRow = Math.min(range.e.r, range.s.r + maxPreviewRows);
          const previewRange = XLSX.utils.encode_range({
            s: { r: range.s.r, c: range.s.c },
            e: { r: previewEndRow, c: range.e.c },
          });

          const previewMatrix = XLSX.utils.sheet_to_json<unknown[]>(worksheet, {
            header: 1,
            range: previewRange,
            blankrows: false,
            raw: false,
            defval: '',
          }) as unknown[][];

          const fallbackHeaders = this.createFallbackHeaders(columnCount);
          const headerValues = (previewMatrix[0] ?? fallbackHeaders).map(v => String(v ?? ''));
          const headers = this.normalizeHeaders(headerValues.length > 0 ? headerValues : fallbackHeaders);

          const rows = previewMatrix
            .slice(1)
            .map(values => this.toRowObject(headers, Array.isArray(values) ? values : []));

          resolve({
            headers,
            rows,
            totalRows,
          });
        } catch (err) {
          reject(err);
        }
      };
      reader.readAsArrayBuffer(file);
    });
  }

  private async parseCsvPreview(file: File, maxPreviewRows: number): Promise<ParsedFileData> {
    if (typeof file.stream !== 'function') {
      const csvText = await file.text();
      return this.parseCsvText(csvText, maxPreviewRows);
    }

    const streamReader = file.stream().getReader();
    const decoder = new TextDecoder('utf-8');

    let buffer = '';
    let headers: string[] = [];
    let delimiter = ',';
    let headerParsed = false;
    let processedLineCount = 0;
    const rows: Record<string, unknown>[] = [];
    let totalRows = 0;

    const processLine = async (rawLine: string): Promise<void> => {
      const line = rawLine.endsWith('\r') ? rawLine.slice(0, -1) : rawLine;

      if (!headerParsed) {
        if (line.trim().length === 0) {
          return;
        }

        const headerLine = line.replace(/^\uFEFF/, '');
        delimiter = this.detectDelimiter(headerLine);
        headers = this.normalizeHeaders(this.parseCsvLine(headerLine, delimiter));
        headerParsed = true;
        return;
      }

      if (line.trim().length === 0) {
        return;
      }

      const values = this.parseCsvLine(line, delimiter);
      totalRows++;

      if (rows.length < maxPreviewRows) {
        rows.push(this.toRowObject(headers, values));
      }

      processedLineCount++;
      if (processedLineCount % 2000 === 0) {
        await this.yieldToBrowser();
      }
    };

    try {
      while (true) {
        const readResult = await streamReader.read();
        if (readResult.done) {
          break;
        }

        buffer += decoder.decode(readResult.value, { stream: true });

        let newlineIndex = buffer.indexOf('\n');
        while (newlineIndex >= 0) {
          const line = buffer.slice(0, newlineIndex);
          buffer = buffer.slice(newlineIndex + 1);
          await processLine(line);
          newlineIndex = buffer.indexOf('\n');
        }
      }

      buffer += decoder.decode();
      if (buffer.length > 0) {
        await processLine(buffer);
      }
    } finally {
      streamReader.releaseLock();
    }

    if (!headerParsed) {
      return { headers: [], rows: [], totalRows: 0 };
    }

    return { headers, rows, totalRows };
  }

  private parseCsvText(text: string, maxPreviewRows: number): ParsedFileData {
    const lines = text.split(/\r?\n/);
    const firstNonEmptyIndex = lines.findIndex(l => l.trim().length > 0);
    if (firstNonEmptyIndex < 0) {
      return { headers: [], rows: [], totalRows: 0 };
    }

    const headerLine = lines[firstNonEmptyIndex].replace(/^\uFEFF/, '');
    const delimiter = this.detectDelimiter(headerLine);
    const headers = this.normalizeHeaders(this.parseCsvLine(headerLine, delimiter));

    const rows: Record<string, unknown>[] = [];
    let totalRows = 0;

    for (let i = firstNonEmptyIndex + 1; i < lines.length; i++) {
      const line = lines[i];
      if (!line || line.trim().length === 0) {
        continue;
      }

      totalRows++;
      if (rows.length < maxPreviewRows) {
        rows.push(this.toRowObject(headers, this.parseCsvLine(line, delimiter)));
      }
    }

    return { headers, rows, totalRows };
  }

  private detectDelimiter(headerLine: string): string {
    const commaCount = (headerLine.match(/,/g) || []).length;
    const semicolonCount = (headerLine.match(/;/g) || []).length;
    return semicolonCount > commaCount ? ';' : ',';
  }

  private parseCsvLine(line: string, delimiter: string): string[] {
    const fields: string[] = [];
    let current = '';
    let inQuotes = false;

    for (let i = 0; i < line.length; i++) {
      const char = line[i];
      const next = i + 1 < line.length ? line[i + 1] : '';

      if (char === '"') {
        if (inQuotes && next === '"') {
          current += '"';
          i++;
        } else {
          inQuotes = !inQuotes;
        }
        continue;
      }

      if (char === delimiter && !inQuotes) {
        fields.push(current.trim());
        current = '';
        continue;
      }

      current += char;
    }

    fields.push(current.trim());
    return fields;
  }

  private normalizeHeaders(rawHeaders: string[]): string[] {
    const seen = new Map<string, number>();

    return rawHeaders.map((header, index) => {
      const base = (header ?? '').trim() || `Column ${index + 1}`;
      const count = seen.get(base) ?? 0;
      seen.set(base, count + 1);

      if (count === 0) {
        return base;
      }

      return `${base}_${count + 1}`;
    });
  }

  private createFallbackHeaders(columnCount: number): string[] {
    const headers: string[] = [];
    for (let i = 0; i < columnCount; i++) {
      headers.push(`Column ${i + 1}`);
    }
    return headers;
  }

  private toRowObject(headers: string[], values: unknown[]): Record<string, unknown> {
    const row: Record<string, unknown> = {};
    for (let i = 0; i < headers.length; i++) {
      row[headers[i]] = values[i] ?? '';
    }
    return row;
  }

  private async yieldToBrowser(): Promise<void> {
    await new Promise<void>((resolve) => setTimeout(resolve, 0));
  }

  detectColumnType(values: unknown[]): string {
    const sample = values.filter(v => v !== null && v !== undefined && v !== '').slice(0, 20);
    if (sample.length === 0) return 'string';

    if (sample.every(v => typeof v === 'number' || !isNaN(Number(v)))) return 'number';
    if (sample.every(v => !isNaN(Date.parse(String(v))))) return 'date';
    if (sample.every(v => String(v).toLowerCase() === 'true' || String(v).toLowerCase() === 'false')) return 'boolean';

    return 'string';
  }
}
