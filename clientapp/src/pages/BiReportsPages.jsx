import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportCurrentTable, fmtDate, fmtMoney, fmtNum } from '../api';
import { PaginationBar, SvgBarChart, SvgHorizontalBarChart, usePagination } from '../components/UiComponents';

// ===== 1. ĐỊNH GIÁ TỒN KHO & PHÂN TÍCH ABC-XYZ (3x3) =====
export function ReportValuationAbcPage({ setSubbarActions, onOpenPart, flash }) {
  const [data, setData] = useState(null);
  const [matrix, setMatrix] = useState([]);
  const [whFilter, setWhFilter] = useState('');

  async function load() {
    try {
      const [res, mat] = await Promise.all([
        api(`/api/v1/reports/valuation-abc?warehouse=${encodeURIComponent(whFilter)}`),
        api(`/api/v1/reports/abc-xyz?warehouse=${encodeURIComponent(whFilter)}`),
      ]);
      setData(res);
      setMatrix(mat.matrix || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [whFilter]);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Bao cao Dinh gia va ABC',
              ['SKU', 'Tên phụ tùng', 'Nhóm', 'Kho', 'ABC', 'Tồn', 'Giá vốn', 'Giá trị vốn', 'Giá trị bán', 'Tỷ trọng %'],
              (data.items || []).map((x) => [x.sku, x.name, x.category, x.warehouseCode, x.abcClass, x.stockQty, x.costPrice, x.costValue, x.sellValue, x.sharePct])
            )
          }
        >
          Xuất Excel báo cáo
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'BAO CAO DINH GIA TON KHO & PHAN TICH ABC',
              ['SKU', 'Tên phụ tùng', 'ABC', 'Tồn', 'Giá trị vốn', 'Giá trị bán', 'Tỷ trọng'],
              (data.items || []).map((x) => [x.sku, x.name, x.abcClass, x.stockQty, fmtMoney(x.costValue), fmtMoney(x.sellValue), x.sharePct + '%'])
            )
          }
        >
          In PDF báo cáo
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.items || [], 15);
  if (!data) return <div className="card muted">Đang tổng hợp báo cáo định giá &amp; ABC...</div>;

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 220 }}>
          <label>Lọc theo Kho</label>
          <select value={whFilter} onChange={(e) => setWhFilter(e.target.value)}>
            <option value="">Tất cả kho</option>
            <option value="KHO-PT01">KHO-PT01 (Hà Nội Hub)</option>
            <option value="KHO-PT02">KHO-PT02 (Đà Nẵng)</option>
            <option value="KHO-PT03">KHO-PT03 (TP.HCM)</option>
          </select>
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-label">Tổng Giá trị Vốn (MAC)</div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>
            {fmtMoney(data.totalCostValue)}
          </div>
          <div className="kpi-sub">
            {data.totalSkus} SKU · {fmtNum(data.totalUnits)} đơn vị
          </div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Tổng Giá trị Bán niêm yết</div>
          <div className="kpi-val">{fmtMoney(data.totalSellValue)}</div>
          <div className="kpi-sub">Biên lợi nhuận gộp tiềm năng</div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Lợi nhuận gộp tiềm năng</div>
          <div className="kpi-val" style={{ color: 'var(--ok)' }}>
            {fmtMoney(data.potentialGrossProfit)}
          </div>
          <div className="kpi-sub">Chênh lệch Giá bán - Giá vốn MAC</div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Giá trị Vốn tồn kho theo Nhóm hàng (triệu đ)</h3>
          </div>
          <SvgBarChart
            data={(data.catSummary || []).map((c) => ({ category: c.category, valM: Math.round(c.costValue / 1000000) }))}
            valueKey="valM"
            labelKey="category"
            formatVal={(v) => `${v}tr`}
          />
        </div>
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Phân bổ Giá trị theo Nhóm ABC</h3>
          </div>
          <SvgHorizontalBarChart
            data={(data.abcSummary || []).map((a) => ({
              label: `Nhóm ${a.abcClass} (${a.skuCount} SKU · ${a.sharePct}%)`,
              value: a.costValue,
              color: a.abcClass === 'A' ? '#047857' : a.abcClass === 'B' ? '#0284c7' : '#d97706',
            }))}
            formatVal={(v) => fmtMoney(v)}
          />
        </div>
      </div>

      {matrix.length > 0 && (
        <div className="card">
          <div className="card-header"><h3 className="card-title">Ma trận Phân loại 3×3 ABC × XYZ (Giá trị COGS × Độ ổn định nhu cầu)</h3></div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', gap: 10 }}>
            {matrix.map((c) => (
              <div key={c.cell} style={{ border: '1px solid var(--border)', borderRadius: 10, padding: '10px 12px', background: c.abc === 'A' ? '#ecfdf5' : '#f8fafc' }}>
                <div style={{ fontWeight: 800, color: 'var(--brand)', fontSize: 14 }}>Nhóm {c.cell} ({c.skuCount} SKU)</div>
                <div className="muted tnum">{fmtNum(c.units)} đv · {fmtMoney(c.costValue)}</div>
              </div>
            ))}
          </div>
        </div>
      )}

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>SKU</th>
                <th>Tên phụ tùng</th>
                <th>Kho / Nhóm</th>
                <th>ABC</th>
                <th className="right">Tồn kho</th>
                <th className="right">Giá vốn BQGQ</th>
                <th className="right">Giá trị vốn</th>
                <th className="right">Giá trị bán</th>
                <th className="right">Tỷ trọng</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((x) => (
                <tr key={x.sku} className="clickable" onClick={() => onOpenPart(x.sku)}>
                  <td className="mono">
                    <b>{x.sku}</b>
                  </td>
                  <td>{x.name}</td>
                  <td>
                    <span className="mono">{x.warehouseCode}</span> · {x.category}
                  </td>
                  <td>
                    <span className="badge primary">{x.abcClass}</span>
                  </td>
                  <td className="right tnum">{x.stockQty}</td>
                  <td className="right tnum">{fmtMoney(x.costPrice)}</td>
                  <td className="right tnum">
                    <b>{fmtMoney(x.costValue)}</b>
                  </td>
                  <td className="right tnum">{fmtMoney(x.sellValue)}</td>
                  <td className="right tnum">{x.sharePct}%</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}

// ===== 2. TUỔI TỒN KHO & HÀNG CHẬM LUÂN CHUYỂN (>90 NGÀY) =====
export function ReportAgingPage({ setSubbarActions, onOpenPart, flash }) {
  const [data, setData] = useState(null);
  const [minDays, setMinDays] = useState(0);

  async function load() {
    try {
      const res = await api(`/api/v1/reports/aging?minDays=${minDays}`);
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [minDays]);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Bao cao Tuoi ton va Hang cham',
              ['SKU', 'Tên phụ tùng', 'Kho / Kệ', 'Tồn', 'Giá trị vốn', 'Số ngày nằm kho', 'Nhóm tuổi', 'Giao dịch cuối'],
              (data.items || []).map((x) => [x.sku, x.name, `${x.warehouseCode}/${x.locationBin || ''}`, x.stockQty, x.costValue, x.daysIdle, x.bucket, fmtDate(x.lastMovedAt)])
            )
          }
        >
          Xuất Excel báo cáo
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'BAO CAO TUOI TON & HANG CHAM LUAN CHUYEN (>90 NGAY)',
              ['SKU', 'Tên phụ tùng', 'Tồn', 'Giá trị vốn', 'Ngày tồn', 'Nhóm tuổi'],
              (data.items || []).map((x) => [x.sku, x.name, x.stockQty, fmtMoney(x.costValue), `${x.daysIdle}d`, x.bucket])
            )
          }
        >
          In PDF báo cáo
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.items || [], 15);
  if (!data) return <div className="card muted">Đang phân tích tuổi tồn kho...</div>;

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 260 }}>
          <label>Lọc ngưỡng ngày không luân chuyển</label>
          <select value={minDays} onChange={(e) => setMinDays(Number(e.target.value))}>
            <option value={0}>Tất cả tồn kho</option>
            <option value={90}>Hàng chậm / Dead Stock (≥ 90 ngày)</option>
            <option value={180}>Dead Stock nghiêm trọng (≥ 180 ngày)</option>
          </select>
        </div>
        <div className="kpi-sub">
          Phát hiện <b>{data.totalSlowDeadSkus} SKU</b> nằm kho ≥ 90 ngày · Tổng vốn chôn:{' '}
          <b style={{ color: 'var(--err)' }}>{fmtMoney(data.totalSlowDeadValue)}</b>
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h3 className="card-title">Cơ cấu Vốn tồn theo Nhóm tuổi lưu kho</h3>
        </div>
        <SvgHorizontalBarChart
          data={(data.buckets || []).map((b) => ({
            label: `${b.bucket} (${b.skuCount} SKU · ${b.units} đv)`,
            value: b.costValue,
            color: b.bucket.includes('180') ? '#dc2626' : b.bucket.includes('91') ? '#d97706' : '#047857',
          }))}
          formatVal={(v) => fmtMoney(v)}
        />
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>SKU</th>
                <th>Tên phụ tùng</th>
                <th>Kho / Kệ</th>
                <th className="right">Tồn kho</th>
                <th className="right">Vốn chôn (MAC)</th>
                <th className="right">Số ngày nằm kho</th>
                <th>Phân loại tuổi tồn</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((x) => (
                <tr key={x.sku} className="clickable" onClick={() => onOpenPart(x.sku)}>
                  <td className="mono">
                    <b>{x.sku}</b>
                  </td>
                  <td>{x.name}</td>
                  <td className="mono">
                    {x.warehouseCode} / {x.locationBin || '—'}
                  </td>
                  <td className="right tnum">
                    {x.stockQty} {x.unit}
                  </td>
                  <td className="right tnum">
                    <b>{fmtMoney(x.costValue)}</b>
                  </td>
                  <td className="right tnum">
                    <b>{x.daysIdle} ngày</b>
                  </td>
                  <td>
                    <span className={`badge ${x.isSlowOrDead ? 'danger' : 'success'}`}>{x.bucket}</span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}

// ===== 3. CẢNH BÁO THIẾU HÀNG, BACKORDER & FIRST-TIME FILL RATE =====
export function ReportStockoutPage({ setSubbarActions, onOpenPart, flash }) {
  const navigate = useNavigate();
  const [data, setData] = useState(null);
  const [extra, setExtra] = useState({ firstTimeFillRatePct: 0, turnoverAnnualized: 0, doiDays: 0 });

  async function load() {
    try {
      const [res, fill] = await Promise.all([api('/api/v1/reports/stockout'), api('/api/v1/reports/fillrate-backorder')]);
      setData(res);
      setExtra({ firstTimeFillRatePct: fill.firstTimeFillRatePct || 0, turnoverAnnualized: fill.turnoverAnnualized || 0, doiDays: fill.doiDays || 0 });
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Canh bao Thieu hang Backorder',
              ['SKU', 'Tên phụ tùng', 'NCC ưu tiên', 'Khả dụng', 'ROP', 'Đang về PO', 'Thiếu hụt ròng', 'Mức độ', 'Gợi ý mua'],
              (data.items || []).map((x) => [x.sku, x.name, x.preferredSupplierCode || '', x.availableQty, x.reorderPoint, x.onOrderQty, x.netDeficit, x.severity, x.suggestedBuyQty])
            )
          }
        >
          Xuất Excel báo cáo
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'CANH BAO THIEU HANG & BACKORDER',
              ['SKU', 'Tên phụ tùng', 'Khả dụng', 'ROP', 'Đang về', 'Mức độ', 'Gợi ý mua'],
              (data.items || []).map((x) => [x.sku, x.name, x.availableQty, x.reorderPoint, x.onOrderQty, x.severity, `+${x.suggestedBuyQty}`])
            )
          }
        >
          In PDF báo cáo
        </button>
        <button type="button" className="btn sm" onClick={() => navigate('/operations/reorder')}>
          Mở Tái đặt hàng →
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.items || [], 15);
  if (!data) return <div className="card muted">Đang phân tích rủi ro thiếu hàng...</div>;

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-label">Hết hàng (Stockout = 0)</div>
          <div className="kpi-val" style={{ color: 'var(--err)' }}>
            {data.stockoutCount} SKU
          </div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Nguy cấp (≤ MinStock)</div>
          <div className="kpi-val" style={{ color: 'var(--warn)' }}>
            {data.criticalCount} SKU
          </div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Cần đặt sớm (≤ ROP)</div>
          <div className="kpi-val" style={{ color: 'var(--info)' }}>
            {data.warningCount} SKU
          </div>
        </div>
        <div className="kpi">
          <div className="kpi-label">First-Time Fill Rate / DOI</div>
          <div className="kpi-val" style={{ color: 'var(--ok)' }}>{extra.firstTimeFillRatePct}%</div>
          <div className="kpi-sub">Turnover: {extra.turnoverAnnualized}x · DOI: {extra.doiDays}d</div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Doanh thu có nguy cơ mất</div>
          <div className="kpi-val">{fmtMoney(data.totalEstimatedLostRevenue)}</div>
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>SKU</th>
                <th>Tên phụ tùng</th>
                <th>NCC ưu tiên</th>
                <th className="right">Khả dụng</th>
                <th className="right">Min / ROP</th>
                <th className="right">Đang về (PO)</th>
                <th>Mức độ</th>
                <th className="right">Gợi ý đặt</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((x) => (
                <tr key={x.sku} className="clickable" onClick={() => onOpenPart(x.sku)}>
                  <td className="mono">
                    <b>{x.sku}</b>
                  </td>
                  <td>{x.name}</td>
                  <td className="mono">{x.preferredSupplierCode || 'NCC-MOBIS'}</td>
                  <td className="right tnum">
                    <b>{x.availableQty}</b>
                  </td>
                  <td className="right tnum">
                    {x.minStock} / {x.reorderPoint}
                  </td>
                  <td className="right tnum">{x.onOrderQty}</td>
                  <td>
                    <span className={`badge ${x.severity === 'Stockout' || x.severity === 'Critical' ? 'danger' : 'warning'}`}>
                      {x.severity}
                    </span>
                  </td>
                  <td className="right tnum">
                    <b style={{ color: 'var(--brand)' }}>+{x.suggestedBuyQty}</b>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}
