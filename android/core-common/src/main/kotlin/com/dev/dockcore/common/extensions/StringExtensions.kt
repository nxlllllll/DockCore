package com.dev.dockcore.common.extensions

/** Returns true for a non-empty sequence of ASCII digits, regardless of numeric range. */
fun String.isAsciiDigitsOnly(): Boolean =
    isNotEmpty() && all { it in '0'..'9' }
