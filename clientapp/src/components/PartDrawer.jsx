import React, { useEffect, useState } from 'react';
import {
  api,
  buildPartSvgDataUrl,
  fmtDT,
  fmtMoney,
  getPartMediaExtras,
  isPdfMediaSrc,
  isVideoMediaSrc,
  savePartMediaExtras,
  splitMediaList,
} from '../api';
import { Drawer, StatusBadge } from './UiComponents';
import { VersionHistoryDrawer } from './AuditDiffComponents';

export function PartDrawer({ sku, showHistory = true, onClose, onMutated, flash }) {
  const [detail, setDetail] = useState(null);
  const [loading, setLoading] = useState(false);
  const [qty, setQty] = useState(5);
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);
  const [imageDraft, setImageDraft] = useState('');
  const [mediaDraft, setMediaDraft] = useState('');
  const [savingMedia, setSavingMedia] = useState(false);
  const [auditOpen, setAuditOpen] = useState(false);

  async function load() {
    if (!sku) return;
    setLoading(true);
    try {
      const d = await api(`/api/parts/${encodeURIComponent(sku)}`);
      setDetail(d);
      const extras = getPartMediaExtras(d?.sku || sku);
      setImageDraft(d?.imageUrl || extras.imageOverride || '');
      setMediaDraft(extras.fileMedia || '');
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

  async function saveDrawerMedia() {
    if (!detail) return;
    setSavingMedia(true);
    try {
      const imgVal = String(imageDraft || '').trim();
      const canSaveApi = !imgVal || /^(\/api\/v1\/media\/|https:\/\/)/i.test(imgVal);
      if (canSaveApi) {
        await api('/api/parts', {
          method: 'POST',
          body: {
            sku: detail.sku,
            name: detail.name,
            price: Number(detail.price || 0),
            stockQty: Number(detail.stockQty || 0),
            imageUrl: imgVal,
          },
        });
      }
      savePartMediaExtras(detail.sku, {
        imageOverride: canSaveApi ? '' : imgVal,
        fileMedia: mediaDraft,
      });
      flash(true, `Đã cập nhật hình ảnh & tài liệu cho ${detail.sku}.`);
      await load();
      if (onMutated) onMutated();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setSavingMedia(false);
    }
  }

  async function handlePartImageFile(ev) {
    const file = ev.target.files?.[0];
    ev.target.value = '';
    if (!file) return;
    const reader = new FileReader();
    reader.onload = async () => {
      const dataUrl = String(reader.result || '');
      try {
        const res = await api('/api/v1/media/upload', {
          method: 'POST',
          body: { ownerType: 'part', ownerId: detail?.sku || sku, fileName: file.name, dataUrl },
        });
        if (res?.url) {
          setImageDraft(res.url);
          return;
        }
      } catch (err) {
        console.warn('[MiniParts] Tải ảnh lên media endpoint thất bại, dùng ảnh nhúng:', err);
      }
      setImageDraft(dataUrl);
    };
    reader.readAsDataURL(file);
  }

  function handlePartDocFile(ev) {
    const file = ev.target.files?.[0];
    ev.target.value = '';
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      const dataUrl = String(reader.result || '');
      setMediaDraft((prev) => (prev ? `${prev}\n${dataUrl}` : dataUrl));
    };
    reader.readAsDataURL(file);
  }

  const primaryThumb = splitMediaList(imageDraft || detail?.imageUrl || '')[0] || buildPartSvgDataUrl(detail?.sku || sku, detail?.name);
  const mediaItems = splitMediaList(mediaDraft);

  return (
    <Drawer title={detail ? `${detail.sku} — ${detail.name}` : `Chi tiết ${sku}`} onClose={onClose}>
      {loading && !detail ? (
        <div className="muted">Đang tải thông tin phụ tùng...</div>
      ) : detail ? (
        <>
          <div style={{ display: 'flex', gap: 12, alignItems: 'center', marginBottom: 12, padding: 10, borderRadius: 10, border: '1px solid var(--border)', background: '#f8fafc' }}>
            <img
              src={primaryThumb}
              alt={detail.name}
              style={{ width: 84, height: 84, objectFit: 'cover', borderRadius: 10, border: '1px solid var(--border)', background: '#ffffff', flexShrink: 0 }}
              onError={(e) => {
                const fb = buildPartSvgDataUrl(detail.sku, detail.name);
                if (e.currentTarget.src !== fb) e.currentTarget.src = fb;
              }}
            />
            <div style={{ flex: 1, minWidth: 0 }}>
              <div style={{ fontWeight: 700, fontSize: 14, marginBottom: 4 }}>{detail.name}</div>
              <div className="row" style={{ flexWrap: 'wrap' }}>
                {detail.lowStock ? (
                  <span className="badge danger">Cần đặt hàng bổ sung</span>
                ) : (
                  <span className="badge success">Tồn kho an toàn</span>
                )}
                <span className="badge primary">Nhóm {detail.abcClass}</span>
                {detail.requiresCoreReturn && <span className="badge warning">Bắt buộc thu hồi xác Core</span>}
                {detail.isHazmat && <span className="badge danger">Hóa chất / Pin (Hazmat)</span>}
                <button type="button" className="btn ghost xs" onClick={() => setAuditOpen(true)}>
                  Lịch sử thay đổi (Diff)
                </button>
              </div>
            </div>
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

          <div className="section-h">Hình ảnh, Video kỹ thuật &amp; Tài liệu PDF</div>
          <div style={{ padding: 10, borderRadius: 10, border: '1px solid var(--border)', marginBottom: 12, background: '#f8fafc' }}>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center', marginBottom: 8 }}>
              <input
                type="text"
                style={{ flex: 1, minWidth: 200 }}
                value={imageDraft}
                onChange={(e) => setImageDraft(e.target.value)}
                placeholder="URL ảnh phụ tùng (https://, /api/v1/media/... hoặc data:image/...)"
              />
              <label className="btn ghost xs" style={{ margin: 0, cursor: 'pointer' }}>
                + Chọn ảnh
                <input type="file" accept="image/*" style={{ display: 'none' }} onChange={handlePartImageFile} />
              </label>
            </div>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center', marginBottom: 8 }}>
              <input
                type="text"
                style={{ flex: 1, minWidth: 200 }}
                value={mediaDraft}
                onChange={(e) => setMediaDraft(e.target.value)}
                placeholder="URL Video MP4/WebM hoặc Tài liệu PDF (ngăn cách ; hoặc xuống dòng)"
              />
              <label className="btn ghost xs" style={{ margin: 0, cursor: 'pointer' }}>
                + Chọn Video / PDF
                <input type="file" accept="video/mp4,video/webm,.pdf,application/pdf,image/*" style={{ display: 'none' }} onChange={handlePartDocFile} />
              </label>
              <button type="button" className="btn sm" disabled={savingMedia} onClick={saveDrawerMedia}>
                {savingMedia ? 'Đang lưu...' : 'Lưu Media'}
              </button>
            </div>
            {mediaItems.length > 0 && (
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 6 }}>
                {mediaItems.map((src, idx) =>
                  isVideoMediaSrc(src) ? (
                    <video key={idx} src={src} controls preload="metadata" style={{ width: '100%', maxHeight: 210, borderRadius: 8, background: '#0f172a' }} />
                  ) : isPdfMediaSrc(src) ? (
                    <a key={idx} href={src} target="_blank" rel="noreferrer" className="btn ghost xs">Tài liệu PDF #{idx + 1} ↗</a>
                  ) : (
                    <img key={idx} src={src} alt={`Ảnh phụ tùng ${idx + 1}`} style={{ width: 96, height: 68, objectFit: 'cover', borderRadius: 8, border: '1px solid var(--border)' }} />
                  )
                )}
              </div>
            )}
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

      <VersionHistoryDrawer
        open={auditOpen}
        onClose={() => setAuditOpen(false)}
        entityType="Part"
        entityId={detail?.sku || sku}
        title={`Lịch sử kiểm toán · ${detail?.sku || sku}`}
        flash={flash}
      />
    </Drawer>
  );
}
