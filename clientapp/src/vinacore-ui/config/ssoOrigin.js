// Single client-side source of truth for the MiniSSO origin.
// Populated from the backend (/api/auth/session -> ssoAuthority, which comes from the SSO_AUTHORITY env var).
// No hardcoded onrender fallback: until known, returns '' (callers must skip cross-origin calls).
const KEY = 'vc_sso_authority_v1';

export function setSsoOrigin(origin) {
  const v = String(origin || '').replace(/\/+$/, '');
  if (!v) return;
  try { window.__VC_SSO_AUTHORITY__ = v; window.localStorage.setItem(KEY, v); } catch {}
  try { window.dispatchEvent(new CustomEvent('vc-sso-origin', { detail: v })); } catch {}
}

export function getSsoOrigin() {
  if (typeof window === 'undefined') return '';
  if (window.__VC_SSO_AUTHORITY__) return window.__VC_SSO_AUTHORITY__;
  try {
    const v = window.localStorage.getItem(KEY);
    if (v) return v;
  } catch {}
  return '';
}

export function isSsoHost() {
  if (typeof window === 'undefined') return false;
  const h = window.location.hostname;
  const isLocal = h === '127.0.0.1' || h === 'localhost';
  return h.includes('minisso') || (isLocal && window.location.port === '5099');
}

export function ssoUrl(path = '') {
  if (isSsoHost()) return path || '/';
  const o = getSsoOrigin();
  return o ? `${o}${path}` : '';
}
