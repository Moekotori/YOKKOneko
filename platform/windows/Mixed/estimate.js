// V8 has no filesystem, web APIs or host objects. Only the bundled models
// and numeric chart data cross the boundary.
function loadMina(factory, base64) {
    return factory({
        locateFile: name => name,
        wasmBinary: Uint8Array.fromBase64(base64),
        instantiateWasm(imports, receive) {
            const module = new WebAssembly.Module(this.wasmBinary);
            const instance = new WebAssembly.Instance(module, imports);
            receive(instance, module);
            return instance.exports;
        }
    });
}

// Companella's ONNX BRANCH_LEQ forest. Each node holds feature, threshold
// and two child indices. Leaves use feature -1 and hold a target weight.
function forestPredictor(base64) {
    const f = new Float32Array(Uint8Array.fromBase64(base64).buffer);
    const start = 2 + f[1];
    return features => {
        let sum = 0;
        for (let root = 2; root < start; root++) {
            let i = start + f[root] * 4;
            while (f[i] >= 0) {
                const left = features[f[i]] <= f[i + 1];
                i = start + 4 * f[i + (left ? 2 : 3)];
            }
            sum = Math.fround(sum + f[i + 1]);
        }
        return Math.fround(sum + f[0]);
    };
}

let predict, mina723, mina740;
async function initializeMixed(trees, marathon, companion) {
    predict = forestPredictor(trees);
    mina723 = await loadMina(Mma.mina723, marathon);
    mina740 = await loadMina(Mma.mina740, companion);
    return true;
}

function estimateMixed(text, speedRate, odFlag, classicMod) {
    const chart = new Mma.OsuFileParser(text);
    chart.process();
    const options = { speedRate, odFlag, classicMod, withGraph: false };
    const sunny = Mma.runSunnyEstimatorFromText(text, options, chart);
    options.precomputedSunnyResult = sunny;
    let rows;
    function msd(module) {
        rows ??= Mma.buildRows(chart);
        return Mma.runOfficialWasm(module, {
            keycount: 4, musicRate: speedRate, scoreGoal: 0.93,
            rowMasks: rows.masks, rowTimes: rows.seconds
        });
    }
    const durationS = (chart.noteStarts.at(-1) - chart.noteStarts[0]) / 1000;
    if (chart.columnCount === 4 && durationS > 300)
        options.marathonCorrection = { durationS, ettValues: msd(mina723) };
    let result = Mma.runMixedEstimatorFromText(text, options, chart);
    if (result.mixedCompanellaPlan) {
        const interlude = Mma.calculateInterludeDifficulty(speedRate, Mma.buildRowsFromParsed(chart.getParsedData()));
        const companion = Mma.classifyCompanellaDifficulty(predict, {
            msdValues: msd(mina740), interludeStar: interlude.overall, sunnyStar: sunny.star
        });
        result = Mma.applyCompanellaToMixedResult(result, companion);
    }
    return JSON.stringify([result.estDiff, result.numericDifficulty, result.companellaCapsule || result.actualEstimatorAlgorithm]);
}
