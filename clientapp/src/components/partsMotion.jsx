import React from 'react';
import { SuitePendingStage, useSuiteChrome, useSuiteMotionPolicy } from './suiteMotion.jsx';
import './partsMotion.css';

export function PartsChrome({ children }) {
  const ref=useSuiteChrome();
  const policy=useSuiteMotionPolicy();
  return <div ref={ref} className="vsky-shell parts-shell" data-suite-motion-root="" data-parts-micro={(policy&2)?'on':'off'}>{children}</div>;
}

export function PartsPending({ full=false, compact=false, scene='data', label }) {
  return <SuitePendingStage full={full} compact={compact} scene={scene} label={label} brand={full?'MiniParts':undefined} className="parts-pending" />;
}
