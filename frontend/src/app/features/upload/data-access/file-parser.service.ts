import { Injectable } from '@angular/core';
import * as XLSX from 'xlsx';

export interface ParsedFileData {
  headers: string[];
  rows: Record<string, unknown>[];
  totalRows: number;
}

@Injectable({ providedIn: 'root' })
export class FileParserService {
  parseFile(file: File, maxPreviewRows = 500): Promise<ParsedFileData> {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onerror = () => reject(new Error('Failed to read file'));
      reader.onload = (e) => {
        try {
          const data = new Uint8Array(e.target?.result as ArrayBuffer);
          const workbook = XLSX.read(data, { type: 'array' });
          const sheetName = workbook.SheetNames[0];
          const worksheet = workbook.Sheets[sheetName];

          const jsonData = XLSX.utils.sheet_to_json<Record<string, unknown>>(worksheet);
          const headers = Object.keys(jsonData[0] || {});

          resolve({
            headers,
            rows: jsonData.slice(0, maxPreviewRows),
            totalRows: jsonData.length,
          });
        } catch (err) {
          reject(err);
        }
      };
      reader.readAsArrayBuffer(file);
    });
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
