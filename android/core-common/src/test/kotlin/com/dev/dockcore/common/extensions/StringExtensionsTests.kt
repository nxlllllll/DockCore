package com.dev.dockcore.common.extensions

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class StringExtensionsTests {
    @Test
    fun acceptsAsciiDigitsRegardlessOfNumericRange() {
        assertTrue("0".isAsciiDigitsOnly())
        assertTrue("00123456789".isAsciiDigitsOnly())
        assertTrue("2147483648".isAsciiDigitsOnly())
    }

    @Test
    fun rejectsEmptyStringsSignsWhitespaceAndNonAsciiDigits() {
        for (value: String in listOf("", "+1", "-1", " 1", "1 ", "1.0", ":", "1a", "1\u0662")) {
            assertFalse("Expected '$value' to be rejected", value.isAsciiDigitsOnly())
        }
    }
}
