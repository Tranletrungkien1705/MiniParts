import React, { useState } from 'react';

/** Ô mật khẩu có nút con mắt Hiện/Ẩn (👁 / 🙈). */
export function PasswordInput(props) {
  const [show, setShow] = useState(false);
  return (
    <span className="pw-field">
      <input {...props} type={show ? 'text' : 'password'} />
      <button
        type="button"
        className="pw-eye"
        onClick={() => setShow((s) => !s)}
        aria-label={show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
        title={show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
      >
        {show ? '🙈' : '👁'}
      </button>
    </span>
  );
}
