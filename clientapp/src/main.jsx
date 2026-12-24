import React from 'react';
import { createRoot } from 'react-dom/client';
import './vinacore-ui/styles/vinacore-responsive.css';
import './index.css';
import './brand.css';
import App from './App';
import { VinaI18nProvider } from './vinacore-ui/index.js';

createRoot(document.getElementById('root')).render(
  <React.StrictMode>
    <VinaI18nProvider>
      <App />
    </VinaI18nProvider>
  </React.StrictMode>
);
