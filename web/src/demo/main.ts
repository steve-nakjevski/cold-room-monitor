import { provideBrowserGlobalErrorListeners } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideRouter, withHashLocation } from '@angular/router';
import { routes } from '../app/app.routes';
import { DemoApp } from './demo-app';
import { provideDemoBackend } from './demo-backend';

bootstrapApplication(DemoApp, {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // GitHub Pages only knows the start page, so the page of the app stands after the #.
    provideRouter(routes, withHashLocation()),
    provideDemoBackend(),
  ],
}).catch((err) => console.error(err));
