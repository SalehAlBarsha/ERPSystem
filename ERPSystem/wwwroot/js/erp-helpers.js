window.erpHelpers = (function () {
    let numericGuardAttached = false;

    function setTheme(themeName) {
        try {
            document.documentElement.setAttribute('data-theme', themeName);
            localStorage.setItem('erp-theme', themeName);
        } catch (e) { }
    }

    function registerNumericDecimalGuard() {
        if (numericGuardAttached) return;
        numericGuardAttached = true;

        document.addEventListener('keypress', function (e) {
            if (e.target && e.target.tagName === 'INPUT') {
                var isNumeric = e.target.closest('.compact-table-input') ||
                    e.target.getAttribute('type') === 'number' ||
                    e.target.closest('.mud-input-numeric') ||
                    e.target.classList.contains('mud-input-number-input');
                if (isNumeric && (e.key === '.' || e.key === ',')) {
                    if (e.target.value.includes('.') || e.target.value.includes(',')) {
                        e.preventDefault();
                    }
                }
            }
        });
    }

    function initSignaturePad(canvasId) {
        var canvas = document.getElementById(canvasId);
        if (!canvas || canvas.dataset.sigBound === 'true') return;
        canvas.dataset.sigBound = 'true';

        var ctx = canvas.getContext('2d');
        ctx.strokeStyle = '#2d3748';
        ctx.lineWidth = 3;
        var drawing = false;

        function getMousePos(canvasDom, touchOrMouseEvent) {
            var rect = canvasDom.getBoundingClientRect();
            var clientX = touchOrMouseEvent.clientX || (touchOrMouseEvent.touches && touchOrMouseEvent.touches[0].clientX);
            var clientY = touchOrMouseEvent.clientY || (touchOrMouseEvent.touches && touchOrMouseEvent.touches[0].clientY);
            return {
                x: clientX - rect.left,
                y: clientY - rect.top
            };
        }

        function draw(e) {
            if (!drawing) return;
            var pos = getMousePos(canvas, e);
            ctx.lineTo(pos.x, pos.y);
            ctx.stroke();
        }

        canvas.addEventListener('mousedown', function (e) {
            drawing = true;
            ctx.beginPath();
            var pos = getMousePos(canvas, e);
            ctx.moveTo(pos.x, pos.y);
        });
        canvas.addEventListener('mousemove', draw);
        canvas.addEventListener('mouseup', function () { drawing = false; });
        canvas.addEventListener('mouseleave', function () { drawing = false; });

        canvas.addEventListener('touchstart', function (e) {
            drawing = true;
            ctx.beginPath();
            var pos = getMousePos(canvas, e);
            ctx.moveTo(pos.x, pos.y);
            e.preventDefault();
        });
        canvas.addEventListener('touchmove', function (e) {
            draw(e);
            e.preventDefault();
        });
        canvas.addEventListener('touchend', function (e) { drawing = false; e.preventDefault(); });
    }

    return {
        setTheme: setTheme,
        registerNumericDecimalGuard: registerNumericDecimalGuard,
        initSignaturePad: initSignaturePad
    };
})();
