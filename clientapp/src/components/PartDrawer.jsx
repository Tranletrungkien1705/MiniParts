import React, { useEffect, useState } from 'react';
import { api, fmtDT, fmtMoney } from '../api';
import { Drawer, StatusBadge } from './UiComponents';

export function PartDrawer({ sku, showHistory = true, onClose, onMutated, flash }) {
  const [detail, setDetail] = useState(null);
  const [loading, setLoading] = useState(false);
  const [qty, setQty] = useState(5);
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);

  async function load() {
    if (!sku) return;
    setLoading(true);
    try {
      const d = await api(`/api/parts/${encodeURIComponent(sku)}`);
      setDetail(d);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    load();
  }, [sku]);

  if (!sku) return null;

  async function doTx(kind) {
    setBusy(true);
    try {
      await api(`/api/parts/${encodeURIComponent(sku)}/${kind}`, {
        method: 'POST',
        body: { qty: Number(qty || 0), note: note.trim() || (kind === 'stock-in' ? 'Nhập kho trực tiếp' : 'Xuất kho trực tiếp') },
      });
      flash(true, `${kind === 'stock-in' ? 'Đã nhập kho' : 'Đã xuất kho'} ${sku}.`);
      await load();
      if (onMutated) onMutated();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Drawer title={detail ? `${detail.sku} — ${detail.name}` : `Chi tiết ${sku}`} onClose={onClose}>
      {loading && !detail ? (
        <div className="muted">Đang tải thông tin phụ tùng...</div>
      ) : detail ? (
        <>
          <div className="row" style={{ marginBottom: 12 }}>
            {detail.lowStock ? (
              <span className="badge danger">Cần đặt hàng bổ sung</span>
            ) : (
              <span className="badge success">Tồn kho an toàn</span>
            )}
            <span className="badge primary">Nhóm {detail.abcClass}</span>
            {detail.requiresCoreReturn && <span className="badge warning">Bắt buộc thu hồi xác Core</span>}
            {detail.isHazmat && <span className="badge danger">Hóa chất / Pin (Hazmat)</span>}
          </div>

          <div className="dl">
            <div className="dl-item">
              <span className="k">SKU / OEM</span>
              <span className="v mono">
                {detail.sku} · {detail.oemCode || '—'}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Kho / Vị trí kệ</span>
              <span className="v mono">
                {detail.warehouseCode} / {detail.locationBin || '—'}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Tồn vật lý / Giữ chỗ / Khả dụng</span>
              <span className="v tnum">
                <b>{detail.stockQty}</b> / {detail.reservedQty} / <b style={{ color: 'var(--ok)' }}>{detail.availableQty}</b> {detail.unit}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Min / ROP / Max</span>
              <span className="v tnum">
                {detail.minStock} / {detail.reorderPoint} / {detail.maxStock}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Giá vốn BQGQ / Giá bán</span>
              <span className="v tnum">
                {fmtMoney(detail.costPrice)} / <b>{fmtMoney(detail.price)}</b>
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Dòng xe tương thích</span>
              <span className="v">{detail.compatibleModels || '—'}</span>
            </div>
          </div>

          <div className="section-h">Nghiệp vụ Nhập / Xuất kho trực tiếp</div>
          <div className="row" style={{ marginBottom: 10 }}>
            <input
              type="number"
              min="1"
              value={qty}
              onChange={(e) => setQty(e.target.value)}
              style={{ maxWidth: 100 }}
            />
            <input
              placeholder="Số phiếu / Ghi chú diễn giải..."
              value={note}
              onChange={(e) => setNote(e.target.value)}
              style={{ flex: 1 }}
            />
            <button type="button" className="btn success sm" disabled={busy} onClick={() => doTx('stock-in')}>
              + Nhập kho
            </button>
            <button type="button" className="btn warning sm" disabled={busy} onClick={() => doTx('stock-out')}>
              - Xuất kho
            </button>
          </div>

          {showHistory && (<>
          <div className="section-h">Thẻ kho gần nhất ({(detail.movements || []).length} giao dịch)</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Thời gian</th>
                  <th>Loại</th>
                  <th className="right">SL</th>
                  <th className="right">Tồn sau</th>
                  <th>Chứng từ</th>
                  <th>Kho</th>
                </tr>
              </thead>
              <tbody>
                {(detail.movements || []).map((m) => (
                  <tr key={m.id}>
                    <td className="mono">{fmtDT(m.at)}</td>
                    <td>
                      <StatusBadge status={m.movementType} />
                    </td>
                    <td className="right tnum">
                      <b>{m.qty > 0 ? `+${m.qty}` : m.qty}</b>
                    </td>
                    <td className="right tnum">{m.balanceAfter}</td>
                    <td className="mono">{m.refNo || '—'}</td>
                    <td className="mono">{m.warehouseCode}</td>
                  </tr>
                ))}
                {(detail.movements || []).length === 0 && (
                  <tr>
                    <td colSpan={6} className="muted">
                      Chưa có giao dịch thẻ kho.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
          </>)}
        </>
      ) : null}
    </Drawer>
  );
}
