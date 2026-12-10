// Vivox's WebGL plugin calls back into C# through Module["dynCall_" + signature] (e.g. dynCall_vi, dynCall_vd).
// Unity 6's Emscripten no longer exports those helpers, so the call throws and Vivox never reports
// "connected" / "joined" (voice chat silently stayed off in the browser). Recreate them from the wasm table.
mergeInto(LibraryManager.library, {
    LD_InstallDynCallShim__deps: ['$getWasmTableEntry'],
    LD_InstallDynCallShim: function () {
        var signatures = ['v', 'vi', 'vd', 'vii', 'vid', 'viii', 'i', 'ii', 'iii'];
        signatures.forEach(function (sig) {
            if (typeof Module['dynCall_' + sig] === 'function') return;
            Module['dynCall_' + sig] = function (ptr) {
                var fn = getWasmTableEntry(ptr);
                return fn.apply(null, Array.prototype.slice.call(arguments, 1));
            };
        });
    }
});
