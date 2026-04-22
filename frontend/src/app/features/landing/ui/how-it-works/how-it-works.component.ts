import { Component, ChangeDetectionStrategy } from '@angular/core';

@Component({
  selector: 'app-how-it-works',
  standalone: true,
  templateUrl: './how-it-works.component.html',
  styleUrl: './how-it-works.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HowItWorksComponent {
  readonly steps = [
    {
      number: 1,
      icon: 'bi-cloud-arrow-up',
      title: 'Upload Files',
      description: 'Upload your source and target CSV or XLSX files with drag-and-drop simplicity.',
    },
    {
      number: 2,
      icon: 'bi-columns-gap',
      title: 'Map Columns',
      description: 'Map source columns to target columns and define which fields to compare.',
    },
    {
      number: 3,
      icon: 'bi-gear',
      title: 'Configure Rules',
      description: 'Set matching rules, tolerances, transformations, and exclusion criteria.',
    },
    {
      number: 4,
      icon: 'bi-clipboard-check',
      title: 'Get Results',
      description: 'Review exact matches, partial matches, and unmatched records with field-level detail.',
    },
  ];
}
