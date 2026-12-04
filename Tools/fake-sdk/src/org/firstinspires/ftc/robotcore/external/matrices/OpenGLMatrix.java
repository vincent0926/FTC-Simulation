package org.firstinspires.ftc.robotcore.external.matrices;

/**
 * 真 SDK 的 OpenGLMatrix 會牽連到整套導航／向量程式。模擬器只需要 Quaternion.toMatrix() 等處的「類別存在且是 MatrixF」，
 * 所以這裡只提供 4×4 欄優先矩陣與建構子（類別驗證與基本讀寫用），不含旋轉／平移輔助方法。
 */
public class OpenGLMatrix extends MatrixF {
    float[] data;

    public OpenGLMatrix() {
        super(4, 4);
        data = new float[16];
        for (int i = 0; i < 4; i++) data[i * 4 + i] = 1f;
    }

    public OpenGLMatrix(float[] data) {
        super(4, 4);
        if (data.length != 16) throw new IllegalArgumentException("需要 16 個元素");
        this.data = data;
    }

    public OpenGLMatrix(MatrixF src) {
        super(4, 4);
        data = new float[16];
        for (int r = 0; r < 4 && r < src.numRows(); r++)
            for (int c = 0; c < 4 && c < src.numCols(); c++) put(r, c, src.get(r, c));
    }

    @Override public MatrixF emptyMatrix(int numRows, int numCols) { return new GeneralMatrixF(numRows, numCols); }

    @Override public float get(int row, int col) { return data[col * 4 + row]; }

    @Override public void put(int row, int col, float value) { data[col * 4 + row] = value; }

    public float[] getData() { return data; }

    public static OpenGLMatrix identityMatrix() { return new OpenGLMatrix(); }
}
