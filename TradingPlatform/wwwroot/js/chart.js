// Candlestick chart (TradingView lightweight-charts 4, vendored in lib/).
window.tradingChart = {
    create(container) {
        const height = () => window.innerWidth < 500 ? 350 : 450;
        const chart = LightweightCharts.createChart(container, {
            width: container.clientWidth,
            height: height(),
            layout: { background: { color: '#172235' }, textColor: '#cbd5e1' },
            grid: { vertLines: { color: '#263247' }, horzLines: { color: '#263247' } },
            rightPriceScale: { borderColor: '#334155' },
            timeScale: { borderColor: '#334155', timeVisible: true, secondsVisible: false }
        });
        const candles = chart.addCandlestickSeries({
            upColor: '#22c55e', downColor: '#ef4444', borderVisible: false,
            wickUpColor: '#22c55e', wickDownColor: '#ef4444'
        });
        const volume = chart.addHistogramSeries({ priceFormat: { type: 'volume' }, priceScaleId: '' });
        volume.priceScale().applyOptions({ scaleMargins: { top: 0.82, bottom: 0 } });

        const observer = new ResizeObserver(() =>
            chart.applyOptions({ width: container.clientWidth, height: height() }));
        observer.observe(container);
        let request = 0;

        return {
            async load(symbol, interval) {
                const current = ++request;
                const query = new URLSearchParams({ symbol, interval, limit: '200' });
                try {
                    const response = await fetch('api/market/klines?' + query);
                    if (!response.ok) return -1;
                    const data = await response.json();
                    if (current !== request) return -2; // a newer request replaced this one
                    candles.setData(data.candles);
                    volume.setData(data.candles.map(c => ({
                        time: c.time,
                        value: c.volume,
                        color: c.close >= c.open ? 'rgba(34,197,94,0.45)' : 'rgba(239,68,68,0.45)'
                    })));
                    chart.timeScale().fitContent();
                    return data.candles.length;
                } catch {
                    return -1;
                }
            },
            dispose() {
                request++;
                observer.disconnect();
                chart.remove();
            }
        };
    }
};
