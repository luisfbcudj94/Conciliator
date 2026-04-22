import { Component, ChangeDetectionStrategy } from '@angular/core';
import { NavbarComponent } from './ui/navbar/navbar.component';
import { HeroComponent } from './ui/hero/hero.component';
import { FeaturesComponent } from './ui/features/features.component';
import { HowItWorksComponent } from './ui/how-it-works/how-it-works.component';
import { PricingComponent } from './ui/pricing/pricing.component';
import { ContactFormComponent } from './ui/contact-form/contact-form.component';
import { FooterComponent } from './ui/footer/footer.component';

@Component({
  selector: 'app-landing-page',
  standalone: true,
  imports: [
    NavbarComponent,
    HeroComponent,
    FeaturesComponent,
    HowItWorksComponent,
    PricingComponent,
    ContactFormComponent,
    FooterComponent,
  ],
  templateUrl: './landing-page.component.html',
  styleUrl: './landing-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LandingPageComponent {}
