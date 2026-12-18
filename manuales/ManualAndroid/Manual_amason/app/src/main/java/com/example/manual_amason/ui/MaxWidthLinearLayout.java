package com.example.manual_amason.ui;

import android.content.Context;
import android.content.res.TypedArray;
import android.util.AttributeSet;
import android.widget.LinearLayout;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

import com.example.manual_amason.R;

/** LinearLayout que no pasa de un ancho máximo (el contenido se centra desde el padre). */
public class MaxWidthLinearLayout extends LinearLayout {

    private int maxContentWidth;

    public MaxWidthLinearLayout(@NonNull Context context) {
        super(context);
    }

    public MaxWidthLinearLayout(@NonNull Context context, @Nullable AttributeSet attrs) {
        super(context, attrs);
        TypedArray a = context.obtainStyledAttributes(attrs, R.styleable.MaxWidthLinearLayout);
        try {
            maxContentWidth = a.getDimensionPixelSize(R.styleable.MaxWidthLinearLayout_maxContentWidth, 0);
        } finally {
            a.recycle();
        }
    }

    @Override
    protected void onMeasure(int widthMeasureSpec, int heightMeasureSpec) {
        int mode = MeasureSpec.getMode(widthMeasureSpec);
        int size = MeasureSpec.getSize(widthMeasureSpec);
        if (maxContentWidth > 0 && mode != MeasureSpec.UNSPECIFIED && size > maxContentWidth) {
            widthMeasureSpec = MeasureSpec.makeMeasureSpec(maxContentWidth, MeasureSpec.EXACTLY);
        }
        super.onMeasure(widthMeasureSpec, heightMeasureSpec);
    }
}
