// jsdom has no canvas: report "no 2D context" quietly instead of logging "Not implemented" for every chart.
// Chart wrappers check canvasSupported() and render a text fallback instead.
HTMLCanvasElement.prototype.getContext = (() => null) as typeof HTMLCanvasElement.prototype.getContext;
