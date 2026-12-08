import React, { useState } from 'react';
import {
  VinaConsentCheckbox,
  validateVinaConsentState,
  submitVinaConsent,
} from '../vinacore-ui/components/VinaConsentCheckbox.jsx';

export function LoginModal({ open, notice, onClose, onLoggedIn }) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [showPwd, setShowPwd] = useState(false);
  const [consentTier1, setConsentTier1] = useState(true);
  const [consentTier2, setConsentTier2] = useState(true);
  const [showConsentErr, setShowConsentErr] = useState(false);
  const [error, setError] = useState(notice || '');
  const [loading, setLoading] = useState(false);

  if (!open) return null;

  async function handleSubmit(e) {
    e.preventDefault();
    const consentCheck = validateVinaConsentState(consentTier1);
    if (!consentCheck.valid) {
      setShowConsentErr(true);
      setError(consentCheck.message);
      return;
    }
    if (!email.trim() || !password) {
      setError('Vui lòng nhập đầy đủ email và mật khẩu.');
      return;
    }
    setError('');
    setShowConsentErr(false);
    setLoading(true);
    try {
      const res = await fetch('/api/auth/login', {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: email.trim(), password }),
      });
      const data = await res.json().catch(() => ({}));
      if (!res.ok) {
        setError(data?.error || 'Sai email hoặc mật khẩu.');
        return;
      }
      try {
        await submitVinaConsent('', {
          email: email.trim(),
          fullName: email.trim().split('@')[0],
          consentProfileAndLogin: consentTier1,
          consentPreferencesAndAiHistory: consentTier2,
        });
      } catch {}
      await onLoggedIn(email.trim());
    } catch {
      setError('Không thể kết nối máy chủ. Vui lòng thử lại.');
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="modal-bg" onClick={(e) => e.target === e.currentTarget && onClose()}>
      <div className="modal sm" role="dialog" aria-modal="true" aria-labelledby="loginTitle">
        <div className="login-hero">
          <div className="login-hero-mark">MP</div>
          <div style={{ flex: 1 }}>
            <h2 id="loginTitle" style={{ margin: 0, fontSize: 16, fontWeight: 800 }}>
              Đăng nhập MiniParts
            </h2>
            <div className="muted">Xác thực tài khoản doanh nghiệp qua MiniSSO</div>
          </div>
          <button type="button" className="btn xs gray" onClick={onClose}>
            Đóng
          </button>
        </div>
        <form onSubmit={handleSubmit} className="modal-body" autoComplete="on">
          <div style={{ marginBottom: 12 }}>
            <label htmlFor="loginEmail">Email tài khoản *</label>
            <input
              id="loginEmail"
              type="email"
              autoComplete="username"
              placeholder="admin@minisso.dev"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
              autoFocus
            />
          </div>
          <div>
            <label htmlFor="loginPassword">Mật khẩu *</label>
            <div style={{ position: 'relative' }}>
              <input
                id="loginPassword"
                type={showPwd ? 'text' : 'password'}
                autoComplete="current-password"
                placeholder="Nhập mật khẩu..."
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
                style={{ paddingRight: 64 }}
              />
              <button
                type="button"
                className="btn xs gray"
                onClick={() => setShowPwd((v) => !v)}
                style={{ position: 'absolute', right: 5, top: '50%', transform: 'translateY(-50%)' }}
              >
                {showPwd ? 'Ẩn' : 'Hiện'}
              </button>
            </div>
          </div>
          <div style={{ marginTop: 12 }}>
            <VinaConsentCheckbox
              consentProfileAndLogin={consentTier1}
              consentPreferencesAndAiHistory={consentTier2}
              onChangeTier1={(v) => {
                setConsentTier1(v);
                if (v) setShowConsentErr(false);
              }}
              onChangeTier2={setConsentTier2}
              showError={showConsentErr}
              disabled={loading}
            />
          </div>
          {(error || notice) && <div className="login-err">{error || notice}</div>}
          <div style={{ marginTop: 16, display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10 }}>
            <span className="muted">Hỗ trợ SSO doanh nghiệp</span>
            <button type="submit" className="btn" disabled={loading || !consentTier1} style={{ minWidth: 130 }}>
              {loading ? 'Đang xác thực...' : 'Đăng nhập'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
