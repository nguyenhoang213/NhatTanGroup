(() => {
    const display = new Intl.NumberFormat('vi-VN', { notation: 'compact', maximumFractionDigits: 1 });
    const full = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
    const red = '#dc2626';
    const blue = '#3a70c8';
    const observers = new Map();
    let tooltipId = 0;
    function initialize() {
        for (const [container, observer] of observers) {
            if (!container.isConnected) { observer.disconnect(); observers.delete(container); }
        }
        document.querySelectorAll('[data-chart]').forEach(container => {
        if (observers.has(container)) return;
        const chart = JSON.parse(container.dataset.chart);
        const canvas = container.querySelector('canvas');
        const ctx = canvas.getContext('2d');
        if (!ctx) return;
        const indexes = chart.labels.map((_, i) => i);
        const tooltip = document.createElement('div');
        tooltip.className = 'chart-tooltip'; tooltip.hidden = true;
        tooltip.id = 'chart-tooltip-' + (++tooltipId); tooltip.setAttribute('role', 'tooltip');
        const heading = document.createElement('strong');
        const details = document.createElement('div');
        tooltip.append(heading, details); container.append(tooltip);
        canvas.tabIndex = 0; canvas.setAttribute('aria-describedby', tooltip.id);
        let selectedIndex = 0;
        const unit = chart.unit || (chart.title.includes('(%)') ? '%' : chart.secondary ? 'thẻ' : 'đ');
        function showDetails(index, pointerX, pointerY) {
            if (index < 0 || index >= indexes.length) { tooltip.hidden = true; return; }
            selectedIndex = index;
            heading.textContent = chart.labels[index]; details.replaceChildren();
            function entry(label, value, color) {
                const row = document.createElement('div'); row.className = 'chart-tooltip-row';
                const swatch = document.createElement('i'); swatch.style.backgroundColor = color;
                const name = document.createElement('span'); name.textContent = label;
                const amount = document.createElement('b'); amount.textContent = full.format(value) + ' ' + unit;
                row.append(swatch, name, amount); details.append(row);
            }
            entry(chart.secondary ? 'Nhập' : unit === '%' ? 'Tỷ trọng' : 'Giá trị', chart.values[index], red);
            if (chart.secondary) entry('Xuất', chart.secondary[index], blue);
            tooltip.hidden = false;
            const left = Math.max(4, Math.min(pointerX + 12, container.clientWidth - tooltip.offsetWidth - 4));
            const below = pointerY + 14;
            const top = below + tooltip.offsetHeight <= container.clientHeight ? below : Math.max(4, pointerY - tooltip.offsetHeight - 12);
            tooltip.style.left = left + 'px'; tooltip.style.top = top + 'px';
        }
        function render() {
            const width = canvas.clientWidth;
            const height = canvas.clientHeight;
            if (!width || !height) return;
            tooltip.hidden = true;
            const ratio = window.devicePixelRatio || 1;
            canvas.width = width * ratio;
            canvas.height = height * ratio;
            ctx.scale(ratio, ratio);
            const left = 48, top = 12, bottom = height - 31, plot = width - left - 10;
            const numbers = [...chart.values, ...(chart.secondary ?? [])];
            const min = Math.min(0, ...numbers);
            const max = Math.max(0, ...numbers);
            const extent = max - min || 1;
            const y = value => bottom - (value - min) / extent * (bottom - top);
            ctx.font = '11px Arial';
            ctx.textAlign = 'right';
            for (let i = 0; i <= 4; i++) {
                const value = min + i * extent / 4;
                const h = y(value);
                ctx.strokeStyle = '#e9eef4';
                ctx.beginPath(); ctx.moveTo(left, h); ctx.lineTo(width - 10, h); ctx.stroke();
                ctx.fillStyle = '#5d6d80'; ctx.fillText(display.format(value), left - 6, h + 4);
            }
            const stride = plot / indexes.length;
            const x = i => left + (i + .5) * stride;
            const dense = indexes.length > width / 60;
            const labelEvery = Math.max(1, Math.ceil(indexes.length / Math.max(2, Math.floor(plot / 75))));
            const line = container.dataset.lines === 'true' || dense && chart.secondary;
            if (line) {
                [[chart.values, red], [chart.secondary, blue]].forEach(([series, color]) => {
                    if (!series) return;
                    ctx.strokeStyle = color; ctx.lineWidth = 2; ctx.beginPath();
                    series.forEach((value, i) => i === 0 ? ctx.moveTo(x(i), y(value)) : ctx.lineTo(x(i), y(value)));
                    ctx.stroke();
                    if (series.length === 1) { ctx.fillStyle = color; ctx.beginPath(); ctx.arc(x(0), y(series[0]), 3, 0, 7); ctx.fill(); }
                });
            } else {
                const bar = Math.max(1, Math.min(stride * .65, 50) / (chart.secondary ? 2 : 1));
                indexes.forEach(i => {
                    const value = chart.values[i];
                    ctx.fillStyle = red;
                    ctx.fillRect(x(i) - (chart.secondary ? bar : bar / 2), Math.min(y(value), y(0)), bar, Math.abs(y(value) - y(0)));
                    if (chart.secondary) {
                        ctx.fillStyle = blue;
                        ctx.fillRect(x(i), y(chart.secondary[i]), bar, y(0) - y(chart.secondary[i]));
                    }
                });
            }
            ctx.fillStyle = '#5d6d80'; ctx.textAlign = 'center';
            indexes.filter(i => i % labelEvery === 0).forEach(i => {
                let label = chart.labels[i];
                while (label.length > 4 && ctx.measureText(label).width > stride * labelEvery - 6) label = label.slice(0, -2) + '…';
                ctx.fillText(label, x(i), height - 10);
            });
            canvas.onpointermove = event => {
                const bounds = canvas.getBoundingClientRect();
                const px = event.clientX - bounds.left, py = event.clientY - bounds.top;
                if (px < left || px > width - 10 || py < top || py > bottom) { tooltip.hidden = true; return; }
                const containerBounds = container.getBoundingClientRect();
                showDetails(Math.floor((px - left) / stride), event.clientX - containerBounds.left, event.clientY - containerBounds.top);
            };
            canvas.onpointerleave = () => { tooltip.hidden = true; };
            canvas.onblur = () => { tooltip.hidden = true; };
            canvas.onfocus = () => showDetails(selectedIndex, x(selectedIndex), top + 12);
            canvas.onkeydown = event => {
                if (event.key === 'Escape') { tooltip.hidden = true; return; }
                if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
                event.preventDefault();
                const index = Math.max(0, Math.min(indexes.length - 1, selectedIndex + (event.key === 'ArrowRight' ? 1 : -1)));
                showDetails(index, x(index), top + 12);
            };
        }
        const observer = new ResizeObserver(render);
        observers.set(container, observer);
        observer.observe(container);
        render();
        });
    }
    initialize();
    document.addEventListener('card:content-updated', initialize);
})();

