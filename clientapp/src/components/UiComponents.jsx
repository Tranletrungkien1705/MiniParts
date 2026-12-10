import React, { useMemo, useRef, useState } from 'react';
import { STATUS_MAP } from '../api';

export function StatusBadge({ status }) {
  const [label, cls] = STATUS_MAP[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

export function usePagination(items, defaultSize = 15) {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(defaultSize);
  const total = items?.length || 0;
  const totalPages = Math.max(1, Math.ceil(total / pageSize));
  const safePage = Math.min(page, totalPages);

  const paged = useMemo(() => {
    const start = (safePage - 1) * pageSize;
    return (items || []).slice(start, start + pageSize);
  }, [items, safePage, pageSize]);

  return {
    page: safePage,
    setPage,
    pageSize,
    setPageSize: (sz) => {
      setPageSize(sz);
      setPage(1);
    },
    total,
    totalPages,
    paged,
  };
}

export function PaginationBar({ page, totalPages, total, pageSize, onPageChange, onPageSizeChange }) {
  return (
    <div className="pagination-bar">
      <div>
        Trang <strong>{page}</strong> / <strong>{totalPages}</strong> · Tổng <strong>{total}</strong> bản ghi
      </div>
      <div className="row">
        <span className="muted">Hiển thị:</span>
        <select value={pageSize} onChange={(e) => onPageSizeChange(Number(e.target.value))}>
          <option value={15}>15 dòng/trang</option>
          <option value={25}>25 dòng/trang</option>
          <option value={50}>50 dòng/trang</option>
        </select>
        <button type="button" className="btn xs ghost" disabled={page <= 1} onClick={() => onPageChange(1)}>
          « Đầu
        </button>
        <button type="button" className="btn xs ghost" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
          ‹ Trước
        </button>
        <button type="button" className="btn xs ghost" disabled={page >= totalPages} onClick={() => onPageChange(page + 1)}>
          Sau ›
        </button>
        <button type="button" className="btn xs ghost" disabled={page >= totalPages} onClick={() => onPageChange(totalPages)}>
          Cuối »
        </button>
      </div>
    </div>
  );
}

export function Modal({ title, onClose, children, footer, small = false }) {
  const downOnBackdrop = useRef(false);
  return (
    <div
      className="modal-bg"
      onMouseDown={(e) => { downOnBackdrop.current = e.target === e.currentTarget; }}
      onClick={(e) => {
        if (downOnBackdrop.current && e.target === e.currentTarget) onClose();
        downOnBackdrop.current = false;
      }}
    >
      <div className={`modal ${small ? 'sm' : ''}`} role="dialog" aria-modal="true">
        <div className="modal-head">
          <h2>{title}</h2>
          <button type="button" className="btn xs gray" onClick={onClose}>
            Đóng
          </button>
        </div>
        <div className="modal-body">{children}</div>
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </div>
  );
}

export function Drawer({ title, onClose, children, footer }) {
  const downOnBackdrop = useRef(false);
  return (
    <div
      className="drawer-bg"
      onMouseDown={(e) => { downOnBackdrop.current = e.target === e.currentTarget; }}
      onClick={(e) => {
        if (downOnBackdrop.current && e.target === e.currentTarget) onClose();
        downOnBackdrop.current = false;
      }}
    >
      <aside className="drawer">
        <div className="drawer-head">
          <h2>{title}</h2>
          <button type="button" className="btn xs gray" onClick={onClose}>
            Đóng
          </button>
        </div>
        <div className="drawer-body">{children}</div>
        <div className="drawer-foot">
          {footer || (
            <button type="button" className="btn gray sm" onClick={onClose}>
              Đóng
            </button>
          )}
        </div>
      </aside>
    </div>
  );
}

/** Vertical Bar Chart with angled non-overlapping X-axis labels */
export function SvgBarChart({ data, valueKey = 'qty', labelKey = 'category', formatVal = (v) => v }) {
  if (!data || data.length === 0) return <div className="muted">Chưa có dữ liệu biểu đồ.</div>;
  const max = Math.max(1, ...data.map((d) => Number(d[valueKey] || 0)));
  const w = 660;
  const h = 270;
  const padL = 56;
  const padR = 20;
  const padT = 24;
  const padB = 82;
  const cw = w - padL - padR;
  const ch = h - padT - padB;
  const step = cw / data.length;
  const bw = Math.min(40, step * 0.56);

  return (
    <svg viewBox={`0 0 ${w} ${h}`} style={{ width: '100%', height: 'auto', display: 'block' }}>
      {[0, 0.25, 0.5, 0.75, 1].map((t) => {
        const y = padT + ch * (1 - t);
        return (
          <g key={t}>
            <line x1={padL} y1={y} x2={w - padR} y2={y} stroke="#e2e8f0" strokeDasharray={t === 0 ? '' : '3 3'} />
            <text x={padL - 8} y={y + 3.5} textAnchor="end" fontSize="10" fill="#64748b">
              {formatVal(Math.round(max * t))}
            </text>
          </g>
        );
      })}
      {data.map((d, i) => {
        const val = Number(d[valueKey] || 0);
        const bh = Math.max(4, (val / max) * ch);
        const x = padL + i * step + (step - bw) / 2;
        const y = padT + ch - bh;
        const rawLbl = String(d[labelKey] || '');
        const lbl = rawLbl.length > 18 ? rawLbl.slice(0, 17) + '…' : rawLbl;
        const cx = x + bw / 2;
        const ly = padT + ch + 14;
        return (
          <g key={rawLbl + i}>
            <title>{`${rawLbl}: ${formatVal(val)}`}</title>
            <rect x={x} y={y} width={bw} height={bh} rx="5" fill="#047857" opacity="0.9" />
            <text x={cx} y={y - 6} textAnchor="middle" fontSize="10.5" fontWeight="700" fill="#0f172a">
              {formatVal(val)}
            </text>
            <text
              x={cx}
              y={ly}
              textAnchor="end"
              fontSize="10.5"
              fill="#475569"
              transform={`rotate(-28 ${cx} ${ly})`}
            >
              {lbl}
            </text>
          </g>
        );
      })}
    </svg>
  );
}

/** Horizontal Bar Chart for clean long-label BI comparison */
export function SvgHorizontalBarChart({ data, valueKey = 'value', labelKey = 'label', color = '#047857', formatVal = (v) => v }) {
  if (!data || data.length === 0) return <div className="muted">Chưa có dữ liệu.</div>;
  const max = Math.max(1, ...data.map((d) => Number(d[valueKey] || 0)));
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
      {data.map((d, i) => {
        const val = Number(d[valueKey] || 0);
        const pct = Math.max(2, Math.round((val / max) * 100));
        return (
          <div key={i}>
            <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, marginBottom: 4 }}>
              <span style={{ fontWeight: 600, color: '#334155' }}>{d[labelKey]}</span>
              <span className="tnum" style={{ fontWeight: 700, color: '#0f172a' }}>
                {formatVal(val)}
              </span>
            </div>
            <div style={{ height: 10, borderRadius: 99, background: '#f1f5f9', overflow: 'hidden' }}>
              <div style={{ height: '100%', width: `${pct}%`, borderRadius: 99, background: d.color || color }} />
            </div>
          </div>
        );
      })}
    </div>
  );
}

export function SvgDonutChart({ slices, centerLabel = 'Chứng từ' }) {
  const total = slices.reduce((a, b) => a + (b.value || 0), 0);
  const denom = total || 1;
  const r = 54;
  const c = 2 * Math.PI * r;
  let off = 0;

  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 18, flexWrap: 'wrap' }}>
      <svg width="160" height="160" viewBox="0 0 160 160">
        <circle cx="80" cy="80" r={r} fill="none" stroke="#f1f5f9" strokeWidth="20" />
        {slices.map((s, idx) => {
          const f = (s.value || 0) / denom;
          const dash = `${f * c} ${c}`;
          const offset = -off;
          off += f * c;
          return (
            <circle
              key={idx}
              cx="80"
              cy="80"
              r={r}
              fill="none"
              stroke={s.color}
              strokeWidth="20"
              strokeDasharray={dash}
              strokeDashoffset={offset}
              transform="rotate(-90 80 80)"
            />
          );
        })}
        <text x="80" y="76" textAnchor="middle" fontSize="22" fontWeight="800" fill="#0f172a">
          {total}
        </text>
        <text x="80" y="94" textAnchor="middle" fontSize="10.5" fill="#64748b">
          {centerLabel}
        </text>
      </svg>
      <div style={{ display: 'flex', flexDirection: 'column', gap: 7, flex: 1, minWidth: 140 }}>
        {slices.map((s, idx) => (
          <div key={idx} style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontSize: 12.5 }}>
            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 7 }}>
              <span style={{ width: 9, height: 9, borderRadius: 3, background: s.color }} />
              {s.label}
            </span>
            <b className="tnum">{s.value}</b>
          </div>
        ))}
      </div>
    </div>
  );
}

// Nhấp đúp dòng bảng: rd(row) mở modal chi tiết chung; rd(row, fn) chạy fn (vd mở form sửa có sẵn).
export function rd(row, fn) {
  return {
    className: 'clickable',
    style: { cursor: 'pointer' },
    title: 'Nhấp đúp để xem chi tiết',
    onDoubleClick: () => (fn ? fn(row) : window.dispatchEvent(new CustomEvent('row-detail', { detail: row }))),
  };
}

const FIELD_LABELS_VI = {
  id: 'Mã ID',
  sku: 'Mã SKU',
  partCode: 'Mã phụ tùng',
  partName: 'Tên phụ tùng',
  name: 'Tên gọi',
  oemCode: 'Mã OEM',
  category: 'Nhóm hàng',
  categoryCode: 'Mã nhóm hàng',
  categoryName: 'Tên nhóm hàng',
  brand: 'Thương hiệu',
  brandCode: 'Mã thương hiệu',
  model: 'Dòng xe',
  modelCode: 'Mã dòng xe',
  vin: 'Số khung (VIN)',
  frameNo: 'Số khung',
  unit: 'Đơn vị tính',
  uom: 'Đơn vị tính',
  unitPrice: 'Đơn giá',
  price: 'Đơn giá',
  listPrice: 'Giá niêm yết',
  salePrice: 'Giá bán',
  costPrice: 'Giá vốn',
  avgCost: 'Giá vốn bình quân',
  stockQty: 'Tồn kho',
  qtyOnHand: 'Tồn thực tế',
  onHandQty: 'Tồn thực tế',
  availableQty: 'Tồn khả dụng',
  reservedQty: 'Đang giữ chỗ',
  incomingQty: 'Đang về kho',
  minStock: 'Tồn tối thiểu',
  maxStock: 'Tồn tối đa',
  reorderPoint: 'Điểm đặt hàng lại',
  safetyStock: 'Tồn an toàn',
  qty: 'Số lượng',
  quantity: 'Số lượng',
  leadTimeDays: 'Thời gian giao (ngày)',
  supplierCode: 'Mã NCC',
  supplierName: 'Tên NCC',
  vendorCode: 'Mã NCC',
  vendorName: 'Tên NCC',
  dealerCode: 'Mã đại lý',
  dealerName: 'Tên đại lý',
  customerCode: 'Mã khách hàng',
  customerName: 'Tên khách hàng',
  warehouseCode: 'Mã kho',
  warehouseName: 'Tên kho',
  binCode: 'Mã vị trí kệ',
  locationCode: 'Mã vị trí',
  orderNo: 'Số đơn hàng',
  poNo: 'Số đơn mua hàng',
  soNo: 'Số đơn bán hàng',
  rmaNo: 'Số phiếu trả hàng',
  invoiceNo: 'Số hóa đơn',
  voucherNo: 'Số chứng từ',
  movementNo: 'Số phiếu kho',
  movementType: 'Loại giao dịch kho',
  refNo: 'Số tham chiếu',
  status: 'Trạng thái',
  total: 'Tổng tiền',
  totalAmount: 'Tổng tiền',
  subTotal: 'Tạm tính',
  vatAmount: 'Tiền thuế GTGT',
  vatRate: 'Thuế suất (%)',
  discount: 'Chiết khấu',
  totalRefund: 'Tổng hoàn tiền',
  creditLimit: 'Hạn mức tín dụng',
  usedCredit: 'Dư nợ đã dùng',
  availableCredit: 'Hạn mức còn lại',
  taxCode: 'Mã số thuế',
  phone: 'Số điện thoại',
  email: 'Email',
  address: 'Địa chỉ',
  contactName: 'Người liên hệ',
  reason: 'Lý do',
  note: 'Ghi chú',
  notes: 'Ghi chú',
  remark: 'Ghi chú',
  description: 'Mô tả',
  createdAt: 'Ngày tạo',
  updatedAt: 'Ngày cập nhật',
  confirmedAt: 'Ngày xác nhận',
  shippedAt: 'Ngày xuất giao',
  deliveredAt: 'Ngày nhận hàng',
  expectedDate: 'Ngày dự kiến',
  createdBy: 'Người tạo',
  updatedBy: 'Người cập nhật',
  isActive: 'Đang hoạt động',
  flagActive: 'Đang hoạt động',
};

const humanize = (k) => {
  if (FIELD_LABELS_VI[k]) return FIELD_LABELS_VI[k];
  const lower = k.charAt(0).toLowerCase() + k.slice(1);
  if (FIELD_LABELS_VI[lower]) return FIELD_LABELS_VI[lower];
  return k.replace(/([A-Z])/g, ' $1').replace(/^./, (c) => c.toUpperCase());
};

export function RowDetailHost() {
  const [row, setRow] = useState(null);
  React.useEffect(() => {
    const h = (e) => setRow(e.detail);
    window.addEventListener('row-detail', h);
    return () => window.removeEventListener('row-detail', h);
  }, []);
  if (!row) return null;
  const entries = Object.entries(row).filter(([, v]) => v === null || typeof v !== 'object');
  return (
    <Modal title="Chi tiết dòng dữ liệu" onClose={() => setRow(null)}>
      <div style={{ display: 'grid', gridTemplateColumns: '180px 1fr', gap: '6px 12px' }}>
        {entries.map(([k, v]) => (
          <React.Fragment key={k}>
            <div className="muted">{humanize(k)}</div>
            <div style={{ wordBreak: 'break-word' }}>
              {v === null || v === '' ? '—' : typeof v === 'boolean' ? (v ? 'Có' : 'Không') : String(v)}
            </div>
          </React.Fragment>
        ))}
      </div>
    </Modal>
  );
}
