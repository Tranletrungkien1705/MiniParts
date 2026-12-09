import React from 'react';

/**
 * Centralized MiniSSO redirect modal (replaces deprecated local password login & removes NĐ 13 from login).
 * NĐ 13/2023 consent is collected strictly on first-time registration at MiniSSO (/register).
 */
export function LoginModal({ open, notice, onClose }) {
  if (!open) return null;

  const startSso = () => {
    const returnTo = `${window.location.pathname}${window.location.search}`;
    window.location.assign(`/api/auth/sso/login?returnTo=${encodeURIComponent(returnTo)}`);
  };

  return (
    <div className="modal-bg">
      <div className="modal sm" role="dialog" aria-modal="true" aria-labelledby="loginTitle">
        <div className="login-hero">
          <div className="login-hero-mark">MP</div>
          <div style={{ flex: 1 }}>
            <h2 id="loginTitle" style={{ margin: 0, fontSize: 16, fontWeight: 800 }}>
              Đăng nhập Tập trung qua MiniSSO
            </h2>
            <div className="muted">Quản trị Tài khoản &amp; Tổ chức dùng chung VinaCore</div>
          </div>
          {onClose && (
            <button type="button" className="btn xs gray" onClick={onClose}>
              Đóng
            </button>
          )}
        </div>
        <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          {notice && <div className="login-err">{notice}</div>}
          <p className="muted" style={{ margin: 0 }}>
            Bấm nút bên dưới để xác thực một lần (SSO) bằng tài khoản doanh nghiệp trên MiniSSO.
          </p>
          <button type="button" className="btn" onClick={startSso}>
            Tiếp tục tới MiniSSO →
          </button>
        </div>
      </div>
    </div>
  );
}
