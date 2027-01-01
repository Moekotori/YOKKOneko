import assert from "node:assert/strict";
import proto from "onnx-proto";

// The pinned Companella model is a single scalar tree ensemble. Preserve
// float32 thresholds and weights, with direct child offsets for the JS host.
export function packForest(bytes) {
    const { graph } = proto.onnx.ModelProto.decode(bytes);
    assert.equal(graph.node.length, 1);
    const [node] = graph.node;
    assert.equal(node.opType, "TreeEnsembleRegressor");
    const a = Object.fromEntries(node.attribute.map(item => [item.name, item]));
    assert.equal(String(a.post_transform.s), "NONE");
    assert.equal(Number(a.n_targets.i), 1);
    assert.equal(a.aggregate_function, undefined); // default SUM
    const trees = a.nodes_treeids.ints.map(Number);
    const ids = a.nodes_nodeids.ints.map(Number);
    const roots = [];
    for (let i = 0; i < ids.length; i++) {
        if (ids[i] === 0) roots.push(i);
        assert.equal(roots[trees[i]] + ids[i], i);
    }
    const data = new Float32Array(2 + roots.length + 4 * ids.length);
    data.set([a.base_values.floats[0], roots.length, ...roots]);
    const offset = i => 2 + roots.length + i * 4;
    for (const [i, mode] of a.nodes_modes.strings.entries()) {
        if (String(mode) === "LEAF") {
            data[offset(i)] = -1;
            continue;
        }
        assert.equal(String(mode), "BRANCH_LEQ");
        const child = key => {
            const index = roots[trees[i]] + Number(a[key].ints[i]);
            assert.equal(trees[index], trees[i]);
            return index;
        };
        data.set([Number(a.nodes_featureids.ints[i]), a.nodes_values.floats[i],
            child("nodes_truenodeids"), child("nodes_falsenodeids")], offset(i));
    }
    for (const [i, weight] of a.target_weights.floats.entries()) {
        const index = roots[Number(a.target_treeids.ints[i])] + Number(a.target_nodeids.ints[i]);
        assert.equal(data[offset(index)], -1);
        data[offset(index) + 1] += weight;
    }
    return Buffer.from(data.buffer);
}
