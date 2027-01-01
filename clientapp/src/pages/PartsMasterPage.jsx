import React, { useEffect, useState } from 'react';
import {
  api,
  buildPartSvgDataUrl,
  downloadExport,
  exportCurrentTable,
  fmtMoney,
  getPartMediaExtras,
  isPdfMediaSrc,
  isVideoMediaSrc,
  savePartMediaExtras,
  splitMediaList,
} from '../api';
import { Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';
import { VersionHistoryDrawer } from '../components/AuditDiffComponents';
import { VinaImageUploader } from '../vinacore-ui';
import { PartIdentityPane, usePartIdentityWorkspace, identityFilters } from './PartIdentityPane';
import { decodeNativePartList } from './partIdentityModel.mjs';
import { PartsPending } from '../components/partsMotion.jsx';

const EMPTY_PART = {
  sku: '',
  oemCode: '',
  name: '',
  category: 'Lọc & Bảo dưỡng',
  unit: 'Cái',
  warehouseCode: 'KHO-PT01',
  locationBin: 'A1-01',
  compatibleModels: '',
  preferredSupplierCode: 'NCC-MOBIS',
  supersededBySku: '',
  costPrice: 180000,
  price: 250000,
  vatRate: 8,
  stockQty: 20,
  minStock: 10,
  maxStock: 80,
  reorderPoint: 15,
  leadTimeDays: 5,
  abcClass: 'B',
  requiresCoreReturn: false,
  isHazmat: false,
  imageUrl: '',
  mediaUrls: '',
};

export function PartsMasterPage({ setSubbarActions, onOpenPart, flash, catalogActor }) {
  const [items, setItems] = useState([]);
  const [categories, setCategories] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [suppliers, setSuppliers] = useState([]);
  const [q, setQ] = useState('');
  const [catFilter, setCatFilter] = useState('');
  const [whFilter, setWhFilter] = useState('');
  const [lowOnly, setLowOnly] = useState(false);
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState(false);
  const [form, setForm] = useState(EMPTY_PART);
  const [saving, setSaving] = useState(false);
  const [auditSku, setAuditSku] = useState(null);
  const identity = usePartIdentityWorkspace(identityFilters(q, catFilter, whFilter, lowOnly), items, catalogActor);
  const visibleItems = identity.listVisible ? items : [];
  const visibleCategories = identity.listVisible ? categories : [];
  const visibleWarehouses = identity.listVisible ? warehouses : [];
  const visibleSuppliers = identity.listVisible ? suppliers : [];

  async function load() {
    const identityTicket = identity.beginList(identityFilters(q, catFilter, whFilter, lowOnly));
    if (!identityTicket) return;
    const read = {catalogIdentityRead:true,catalogCredential:identityTicket.owner.credential,signal:identityTicket.abort.signal};
    try {
      const qs = new URLSearchParams();
      if (q.trim()) qs.set('q', q.trim());
      if (catFilter) qs.set('category', catFilter);
      if (whFilter) qs.set('warehouse', whFilter);
      if (lowOnly) qs.set('lowStockOnly', 'true');
      const [res, cats, whs, sups] = await Promise.all([
        api('/api/parts?' + qs.toString(), read),
        api('/api/v1/master/categories', read),
        api('/api/v1/master/warehouses', read),
        api('/api/v1/master/suppliers', read),
      ]);
      const nextItems = decodeNativePartList(res);
      if (!nextItems || ![cats,whs,sups].every(x=>Array.isArray(x?.items))) {
        identity.failList(identityTicket,'held');
        return;
      }
      if (!identity.finishList(identityTicket,nextItems)) return;
      setItems(nextItems);
      setCategories(cats.items);
      setWarehouses(whs.items);
      setSuppliers(sups.items);
    } catch (e) {
      if (identity.failList(identityTicket) && e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() => downloadExport('/api/v1/export/parts.xlsx', 'phu-tung-ton-kho.xlsx').catch((e) => flash(false, e.message))}
        >
          Xuất Excel (.xlsx)
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() => downloadExport('/api/v1/export/parts.pdf', 'bang-gia-ton-kho-phu-tung.pdf').catch((e) => flash(false, e.message))}
        >
          In / Tải PDF
        </button>
        <button
          type="button"
          className="btn sm"
          onClick={() => {
            setEditing(false);
            setForm(EMPTY_PART);
            setModalOpen(true);
          }}
        >
          + Thêm Phụ tùng OEM
        </button>
      </>
    );
    load();
  }, []);

  const { page, setPage, pageSize, setPageSize, total, totalPages, paged } = usePagination(visibleItems, 15);

  function openEdit(p) {
    const extras = getPartMediaExtras(p.sku);
    setEditing(true);
    setForm({
      sku: p.sku,
      oemCode: p.oemCode || '',
      name: p.name,
      category: p.category,
      unit: p.unit,
      warehouseCode: p.warehouseCode || 'KHO-PT01',
      locationBin: p.locationBin || '',
      compatibleModels: p.compatibleModels || '',
      preferredSupplierCode: p.preferredSupplierCode || '',
      supersededBySku: p.supersededBySku || '',
      costPrice: p.costPrice,
      price: p.price,
      vatRate: p.vatRate || 8,
      stockQty: p.stockQty,
      minStock: p.minStock,
      maxStock: p.maxStock || 100,
      reorderPoint: p.reorderPoint || 15,
      leadTimeDays: p.leadTimeDays || 5,
      abcClass: p.abcClass || 'B',
      requiresCoreReturn: !!p.requiresCoreReturn,
      isHazmat: !!p.isHazmat,
      imageUrl: p.imageUrl || extras.imageOverride || '',
      mediaUrls: extras.fileMedia || '',
    });
    setModalOpen(true);
  }

  async function savePart(e) {
    e.preventDefault();
    setSaving(true);
    try {
      const cleanImgForApi = /^(\/api\/v1\/media\/|https:\/\/)/i.test(String(form.imageUrl || '').trim())
        ? String(form.imageUrl).trim()
        : '';
      await api('/api/parts', {
        method: 'POST',
        body: {
          ...form,
          oemCode: form.oemCode || null,
          locationBin: form.locationBin || null,
          compatibleModels: form.compatibleModels || null,
          preferredSupplierCode: form.preferredSupplierCode || null,
          supersededBySku: form.supersededBySku || null,
          imageUrl: cleanImgForApi,
          costPrice: Number(form.costPrice || 0),
          price: Number(form.price || 0),
          vatRate: Number(form.vatRate || 8),
          stockQty: Number(form.stockQty || 0),
          minStock: Number(form.minStock || 0),
          maxStock: Number(form.maxStock || 0),
          reorderPoint: Number(form.reorderPoint || 0),
          leadTimeDays: Number(form.leadTimeDays || 5),
        },
      });
      savePartMediaExtras(form.sku, {
        imageOverride: cleanImgForApi ? '' : (form.imageUrl || ''),
        fileMedia: form.mediaUrls || '',
      });
      setModalOpen(false);
      flash(true, editing ? `Đã cập nhật SKU ${form.sku}.` : `Đã thêm mới SKU ${form.sku}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    } finally {
      setSaving(false);
    }
  }

  async function deletePart(p) {
    if (!window.confirm(`Xóa phụ tùng ${p.sku} (${p.name}) khỏi danh mục?`)) return;
    try {
      await api(`/api/parts/${encodeURIComponent(p.sku)}`, { method: 'DELETE' });
      flash(true, `Đã xóa SKU ${p.sku}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar parts-master-filters">
        <div className="f-item">
          <label>Tìm SKU / Mã OEM / Tên / Dòng xe</label>
          <input
            value={q}
            onChange={(e) => { identity.invalidate(); setQ(e.target.value); }}
            onKeyDown={(e) => e.key === 'Enter' && load()}
            placeholder="VD: PT-OIL, 58101, Tucson..."
          />
        </div>
        <div className="f-item" style={{ maxWidth: 210 }}>
          <label>Nhóm phụ tùng</label>
          <select value={catFilter} onChange={(e) => { identity.invalidate(); setCatFilter(e.target.value); }}>
            <option value="">Tất cả nhóm</option>
            {visibleCategories.map((c) => (
              <option key={c.code} value={c.name}>
                {c.name}
              </option>
            ))}
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 170 }}>
          <label>Kho hàng</label>
          <select value={whFilter} onChange={(e) => { identity.invalidate(); setWhFilter(e.target.value); }}>
            <option value="">Tất cả kho</option>
            {visibleWarehouses.map((w) => (
              <option key={w.code} value={w.code}>
                {w.code}
              </option>
            ))}
          </select>
        </div>
        <label className="row" style={{ marginBottom: 6, cursor: 'pointer' }}>
          <input type="checkbox" checked={lowOnly} onChange={(e) => { identity.invalidate(); setLowOnly(e.target.checked); }} />
          <span>Chỉ hiện dưới MinStock</span>
        </label>
        <button type="button" className="btn sm" data-suite-action="" onClick={load}>
          Lọc dữ liệu
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Danh muc Phu tung OEM',
              ['SKU', 'Mã OEM', 'Tên phụ tùng', 'Dòng xe', 'Kho', 'Kệ Bin', 'Giá vốn', 'Giá bán', 'Tồn', 'Khả dụng', 'Min', 'Max', 'ABC'],
              visibleItems.map((p) => [
                p.sku,
                p.oemCode || '',
                p.name,
                p.compatibleModels || '',
                p.warehouseCode,
                p.locationBin || '',
                p.costPrice,
                p.price,
                p.stockQty,
                p.availableQty,
                p.minStock,
                p.maxStock,
                p.abcClass,
              ])
            ).catch((e) => flash(false, e.message))
          }
        >
          Excel bảng lọc
        </button>
      </div>

      <div className="card parts-master-table" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Ảnh</th>
                <th>SKU / OEM</th>
                <th>Tên phụ tùng &amp; Dòng xe</th>
                <th>Nhóm / Kho-Kệ</th>
                <th className="right">Giá vốn</th>
                <th className="right">Giá bán</th>
                <th className="right">Tồn (Khả dụng)</th>
                <th className="right">Min / Max</th>
                <th>ABC / Cảnh báo</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {paged.map((p) => (
                <tr key={p.sku} {...rd(p, () => onOpenPart(p.sku, { history: false }))}>
                  <td>
                    <img
                      src={splitMediaList(p.imageUrl || getPartMediaExtras(p.sku).imageOverride)[0] || buildPartSvgDataUrl(p.sku, p.name)}
                      alt={p.name}
                      style={{ width: 42, height: 42, objectFit: 'cover', borderRadius: 8, border: '1px solid var(--border)', display: 'block', background: '#f8fafc' }}
                      onError={(e) => {
                        const fb = buildPartSvgDataUrl(p.sku, p.name);
                        if (e.currentTarget.src !== fb) e.currentTarget.src = fb;
                      }}
                    />
                  </td>
                  <td className="mono">
                    <b>{p.sku}</b>
                    <div className="muted">{p.oemCode || '—'}</div>
                  </td>
                  <td>
                    <b>{p.name}</b>
                    <div className="muted">{p.compatibleModels || 'Đa dòng xe'}</div>
                  </td>
                  <td>
                    {p.category}
                    <div className="muted mono">
                      {p.warehouseCode} · {p.locationBin || '—'}
                    </div>
                  </td>
                  <td className="right tnum">{fmtMoney(p.costPrice)}</td>
                  <td className="right tnum">
                    <b>{fmtMoney(p.price)}</b>
                  </td>
                  <td className="right tnum">
                    <b>{p.stockQty}</b> <span className="muted">({p.availableQty})</span> {p.unit}
                  </td>
                  <td className="right tnum">
                    {p.minStock} / {p.maxStock}
                  </td>
                  <td>
                    <span className="badge primary" style={{ marginRight: 4 }}>
                      {p.abcClass}
                    </span>
                    {p.lowStock ? (
                      <span className="badge danger">Dưới Min</span>
                    ) : (
                      <span className="badge success">Đủ tồn</span>
                    )}
                  </td>
                  <td className="right" onClick={(e) => e.stopPropagation()}>
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      <button type="button" className="parts-id-control" data-suite-action="" data-part-identity={p.sku} aria-controls="parts-identity-pane" aria-pressed={identity.view.selected?.id === p.id && identity.view.selected?.sku === p.sku} disabled={!identity.canOpen(p)} onClick={(e) => identity.open(p, e.currentTarget)} onDoubleClick={(e) => e.stopPropagation()}>
                        Xem hồ sơ mã
                      </button>
                      <button type="button" className="btn xs ghost" onClick={() => setAuditSku(p.sku)}>
                        Diff
                      </button>
                      <button type="button" className="btn xs ghost" onClick={() => openEdit(p)}>
                        Sửa
                      </button>
                      <button type="button" className="btn xs danger" onClick={() => deletePart(p)}>
                        Xóa
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
              {paged.length === 0 && (
                <tr>
                  <td colSpan={10} className="muted">
                    {identity.listState==='loading'?<PartsPending compact label="Đang tải danh mục phụ tùng hiện tại…" />:identity.listState==='held'?<p role="status">Chưa xác minh được danh mục của phiên hiện tại. Hãy tải lại trang hoặc lọc lại dữ liệu.</p>:identity.listState==='error'?<p role="alert">Không tải được danh mục. Bấm Lọc dữ liệu để thử lại.</p>:identity.listState==='ready'?'Không tìm thấy phụ tùng phù hợp.':'Bấm Lọc dữ liệu để tải danh mục hiện tại.'}
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
        <PaginationBar
          page={page}
          totalPages={totalPages}
          total={total}
          pageSize={pageSize}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
        />
      </div>
      <PartIdentityPane workspace={identity} />

      {modalOpen && (
        <Modal
          title={editing ? `Cập nhật Phụ tùng ${form.sku}` : 'Thêm Phụ tùng OEM mới'}
          onClose={() => setModalOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setModalOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="partForm" className="btn sm" disabled={saving}>
                {saving ? 'Đang lưu...' : 'Lưu phụ tùng'}
              </button>
            </>
          }
        >
          <form id="partForm" onSubmit={savePart}>
            <div className="form-grid">
              <div style={{ gridColumn: '1 / -1' }}>
                <VinaImageUploader
                  label="Ảnh phụ tùng (Tải tệp lên DB / R2)"
                  value={form.imageUrl}
                  onChange={(url) => setForm((f) => ({ ...f, imageUrl: url }))}
                  uploadEndpoint="/api/v1/media/upload"
                  ownerType="part"
                  ownerId={form.sku}
                />
                <div style={{ display: 'flex', gap: 8, marginTop: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                  <input
                    type="text"
                    style={{ flex: 1, minWidth: 220 }}
                    value={form.imageUrl}
                    onChange={(e) => setForm((f) => ({ ...f, imageUrl: e.target.value }))}
                    placeholder="Dán URL ảnh (https://, /api/v1/media/... hoặc data:image/...)"
                  />
                  <label className="btn ghost sm" style={{ margin: 0, cursor: 'pointer' }}>
                    + Chọn ảnh từ máy
                    <input
                      type="file"
                      accept="image/*"
                      style={{ display: 'none' }}
                      onChange={(ev) => {
                        const file = ev.target.files?.[0];
                        if (!file) return;
                        const reader = new FileReader();
                        reader.onload = () => setForm((f) => ({ ...f, imageUrl: String(reader.result || '') }));
                        reader.readAsDataURL(file);
                        ev.target.value = '';
                      }}
                    />
                  </label>
                </div>
              </div>
              <div style={{ gridColumn: '1 / -1' }}>
                <label>Video hướng dẫn lắp đặt / Tài liệu PDF đính kèm</label>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                  <input
                    type="text"
                    style={{ flex: 1, minWidth: 220 }}
                    value={form.mediaUrls}
                    onChange={(e) => setForm((f) => ({ ...f, mediaUrls: e.target.value }))}
                    placeholder="Dán URL Video MP4/WebM hoặc PDF (ngăn cách bằng dấu ; hoặc xuống dòng)..."
                  />
                  <label className="btn ghost sm" style={{ margin: 0, cursor: 'pointer' }}>
                    + Chọn Video / PDF
                    <input
                      type="file"
                      accept="video/mp4,video/webm,.pdf,application/pdf,image/*"
                      style={{ display: 'none' }}
                      onChange={(ev) => {
                        const file = ev.target.files?.[0];
                        if (!file) return;
                        const reader = new FileReader();
                        reader.onload = () => {
                          const dataUrl = String(reader.result || '');
                          setForm((f) => ({ ...f, mediaUrls: f.mediaUrls ? `${f.mediaUrls}\n${dataUrl}` : dataUrl }));
                        };
                        reader.readAsDataURL(file);
                        ev.target.value = '';
                      }}
                    />
                  </label>
                </div>
                {form.mediaUrls && (
                  <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 8 }}>
                    {splitMediaList(form.mediaUrls).map((src, idx) =>
                      isVideoMediaSrc(src) ? (
                        <video key={idx} src={src} controls preload="metadata" style={{ maxWidth: 280, maxHeight: 160, borderRadius: 8, background: '#0f172a' }} />
                      ) : isPdfMediaSrc(src) ? (
                        <a key={idx} href={src} target="_blank" rel="noreferrer" className="btn ghost xs">Tài liệu PDF #{idx + 1} ↗</a>
                      ) : (
                        <img key={idx} src={src} alt={`Tệp đính kèm ${idx + 1}`} style={{ width: 96, height: 68, objectFit: 'cover', borderRadius: 8, border: '1px solid var(--border)' }} />
                      )
                    )}
                  </div>
                )}
              </div>
              <div>
                <label>Mã SKU *</label>
                <input
                  value={form.sku}
                  disabled={editing}
                  onChange={(e) => setForm({ ...form, sku: e.target.value.toUpperCase() })}
                  placeholder="PT-NEW-01"
                  required
                />
              </div>
              <div>
                <label>Mã OEM</label>
                <input value={form.oemCode} onChange={(e) => setForm({ ...form, oemCode: e.target.value })} placeholder="26300-35505" />
              </div>
              <div>
                <label>Tên phụ tùng *</label>
                <input value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} required />
              </div>
              <div>
                <label>Nhóm hàng</label>
                <select value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })}>
                  {visibleCategories.map((c) => (
                    <option key={c.code} value={c.name}>
                      {c.name}
                    </option>
                  ))}
                  {!visibleCategories.some((c) => c.name === form.category) && <option value={form.category}>{form.category}</option>}
                </select>
              </div>
              <div>
                <label>Đơn vị tính</label>
                <input value={form.unit} onChange={(e) => setForm({ ...form, unit: e.target.value })} />
              </div>
              <div>
                <label>Kho chính</label>
                <select value={form.warehouseCode || ''} onChange={(e) => setForm({ ...form, warehouseCode: e.target.value })}>
                  <option value="">-- Chọn kho --</option>
                  {visibleWarehouses.map((w) => (
                    <option key={w.code} value={w.code}>
                      {w.code} — {w.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Vị trí kệ (Bin)</label>
                <input value={form.locationBin} onChange={(e) => setForm({ ...form, locationBin: e.target.value })} />
              </div>
              <div>
                <label>Dòng xe tương thích</label>
                <input value={form.compatibleModels} onChange={(e) => setForm({ ...form, compatibleModels: e.target.value })} placeholder="Accent, Creta, Tucson..." />
              </div>
              <div>
                <label>NCC ưu tiên</label>
                <select value={form.preferredSupplierCode} onChange={(e) => setForm({ ...form, preferredSupplierCode: e.target.value })}>
                  <option value="">-- Chọn NCC --</option>
                  {visibleSuppliers.map((s) => (
                    <option key={s.code} value={s.code}>
                      {s.code} — {s.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Giá vốn (đ)</label>
                <input type="number" min="0" value={form.costPrice} onChange={(e) => setForm({ ...form, costPrice: e.target.value })} />
              </div>
              <div>
                <label>Giá bán (đ) *</label>
                <input type="number" min="0" value={form.price} onChange={(e) => setForm({ ...form, price: e.target.value })} required />
              </div>
              <div>
                <label>Thuế VAT (%)</label>
                <select value={form.vatRate} onChange={(e) => setForm({ ...form, vatRate: Number(e.target.value) })}>
                  <option value={8}>8%</option>
                  <option value={10}>10%</option>
                </select>
              </div>
              <div>
                <label>Tồn kho vật lý</label>
                <input type="number" min="0" value={form.stockQty} onChange={(e) => setForm({ ...form, stockQty: e.target.value })} />
              </div>
              <div>
                <label>Tồn tối thiểu (MinStock)</label>
                <input type="number" min="0" value={form.minStock} onChange={(e) => setForm({ ...form, minStock: e.target.value })} />
              </div>
              <div>
                <label>Điểm đặt lại (ROP)</label>
                <input type="number" min="0" value={form.reorderPoint} onChange={(e) => setForm({ ...form, reorderPoint: e.target.value })} />
              </div>
              <div>
                <label>Tồn tối đa (MaxStock)</label>
                <input type="number" min="0" value={form.maxStock} onChange={(e) => setForm({ ...form, maxStock: e.target.value })} />
              </div>
              <div>
                <label>Phân nhóm ABC</label>
                <select value={form.abcClass} onChange={(e) => setForm({ ...form, abcClass: e.target.value })}>
                  <option value="A">Nhóm A (Giá trị cao)</option>
                  <option value="B">Nhóm B (Trung bình)</option>
                  <option value="C">Nhóm C (Tiêu hao thấp)</option>
                </select>
              </div>
              <div>
                <label>Mã thay thế (Supersession)</label>
                <input value={form.supersededBySku} onChange={(e) => setForm({ ...form, supersededBySku: e.target.value.toUpperCase() })} placeholder="SKU mới nếu có" />
              </div>
            </div>
            <div className="row" style={{ marginTop: 12 }}>
              <label className="row" style={{ cursor: 'pointer' }}>
                <input type="checkbox" checked={form.requiresCoreReturn} onChange={(e) => setForm({ ...form, requiresCoreReturn: e.target.checked })} />
                <span>Thu hồi xác cũ (Core Return)</span>
              </label>
              <label className="row" style={{ cursor: 'pointer' }}>
                <input type="checkbox" checked={form.isHazmat} onChange={(e) => setForm({ ...form, isHazmat: e.target.checked })} />
                <span>Hóa chất / Pin LFP (Hazmat)</span>
              </label>
            </div>
          </form>
        </Modal>
      )}

      <VersionHistoryDrawer
        open={Boolean(auditSku)}
        onClose={() => setAuditSku(null)}
        entityType="Part"
        entityId={auditSku}
        title={`Lịch sử thay đổi phụ tùng · ${auditSku || ''}`}
        flash={flash}
      />
    </>
  );
}
