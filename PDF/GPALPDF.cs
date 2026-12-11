// =============================================================================
// GPAL - Generally Positive Automation Library
// Copyright © 2026 Software Decisions, Inc. All rights reserved.
//
// This file is part of GPAL.
// Licensed under the Apache License, Version 2.0
//
// Primary development, architecture, and vision by Michael B. Vederman,
// CEO of Software Decisions, Inc., Texas.
//
// Internal development maintained privately.
// Public releases appear on GitHub: https://github.com/SoftwareDecisionsInc/GPAL.
//
// See LICENSE for full terms.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using Docnet.Core;
using Docnet.Core.Models;
using Docnet.Core.Readers;

namespace GenerallyPositive.PDF
{
    /// <summary>
    /// PDF reading for GPAL. GPAL reads PDFs through whatever reader is registered with it and carries none of its
    /// own, so a workflow that reads PDFs adds this package and registers it once at startup.
    /// </summary>
    /// <example>
    /// <code>
    /// GPALPDF.Register();
    ///
    /// IGPALGrid&lt;string&gt; rows = null;
    /// GPAL.PDF
    ///     .WithInput((GPALFile)@"C:\downloads\statement.pdf")
    ///     .SaveTo(ref rows);
    /// </code>
    /// </example>
    public static class GPALPDF
    {
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string fileName);

        /// <summary>
        /// Hands GPAL the PDFium reader, so GPAL.PDF can read. Call it once, before the first GPAL.PDF.
        /// <br/><br/>
        /// On .NET Framework an AnyCPU program runs 32-bit or 64-bit depending on Prefer 32-bit, and PDFium has to
        /// match it, so this loads the one that does from the x86 or x64 folder beside the program. On .NET the
        /// runtime picks the matching one itself.
        /// </summary>
        public static void Register()
        {
#if NETFRAMEWORK
            string pdfium = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, true == Environment.Is64BitProcess ? "x64" : "x86", "pdfium.dll");

            if (IntPtr.Zero == LoadLibrary(pdfium))
                GPAL.PublishSimpleEvent(Enums.GPALEventType.WARNING, $"[{pdfium}] could not be loaded, so PDFium is taken from beside the program, which works only when it is the [{(true == Environment.Is64BitProcess ? 64 : 32)}]-bit one");
#endif
            GPAL.RegisterPDFReader(new PdfiumReader());
        }
    }

    /// <summary>
    /// Opens PDFs with PDFium.
    /// </summary>
    internal sealed class PdfiumReader : IPDFReader
    {
        public IPDFDocument Open(string path)
        {
            return new PdfiumDocument(path);
        }
    }

    /// <summary>
    /// An open PDF. PDFium is one library for the whole process and is not safe to call from two threads at
    /// once, so every call goes through one lock.
    /// </summary>
    internal sealed class PdfiumDocument : IPDFDocument
    {
        private static readonly object PdfiumLock = new object();

        private const double POINTS_PER_INCH = 72.0;

        private readonly string path;

        // PDFium gives character boxes in whole numbers at the scale a document is opened at, which at scale 1,
        // points, rounds a narrow letter such as l or 1 to no width. Opened at this scale and divided back down,
        // the boxes keep a quarter of a point
        private const double CHARACTER_SCALE = 4.0;

        // opened at CHARACTER_SCALE, for the characters, the text and the page count
        private readonly IDocReader pointsReader;

        public int PageCount { get; }

        internal PdfiumDocument(string path)
        {
            this.path = path;

            lock (PdfiumLock)
            {
                pointsReader = DocLib.Instance.GetDocReader(path, new PageDimensions(CHARACTER_SCALE));

                // a document that opens but cannot be counted is closed here, since the caller never gets it to close
                try
                {
                    PageCount = pointsReader.GetPageCount();
                }
                catch
                {
                    pointsReader.Dispose();
                    throw;
                }
            }
        }

        public List<PageCharacter> ReadPageCharacters(int pageIndex)
        {
            List<PageCharacter> retVal;

            lock (PdfiumLock)
                using (IPageReader page = pointsReader.GetPageReader(pageIndex))
                    retVal = page.GetCharacters()
                        .Select(character => new PageCharacter
                        {
                            Char = character.Char,
                            Box = RectangleF.FromLTRB((float)(character.Box.Left / CHARACTER_SCALE), (float)(character.Box.Top / CHARACTER_SCALE), (float)(character.Box.Right / CHARACTER_SCALE), (float)(character.Box.Bottom / CHARACTER_SCALE))
                        })
                        .ToList();

            return retVal;
        }

        public string ReadPageText(int pageIndex)
        {
            string retVal;

            lock (PdfiumLock)
                using (IPageReader page = pointsReader.GetPageReader(pageIndex))
                    retVal = page.GetText();

            return retVal;
        }

        public Bitmap RenderPage(int pageIndex, int dpi)
        {
            Bitmap retVal;
            byte[] pixels;
            int width;
            int height;

            // PDFium draws at a scale, 1 being 72 DPI, and draws the page's background transparent
            lock (PdfiumLock)
                using (IDocReader scaledReader = DocLib.Instance.GetDocReader(path, new PageDimensions(dpi / POINTS_PER_INCH)))
                using (IPageReader page = scaledReader.GetPageReader(pageIndex))
                {
                    pixels = page.GetImage();
                    width = page.GetPageWidth();
                    height = page.GetPageHeight();
                }

            using (Bitmap drawn = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                BitmapData data = drawn.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                drawn.UnlockBits(data);

                // onto white, since OCR and picture viewers read a transparent background as black. Drawn pixel for
                // pixel into the whole page, and the resolution set after, since drawing at a resolution scales
                retVal = new Bitmap(width, height, PixelFormat.Format24bppRgb);

                using (Graphics graphics = Graphics.FromImage(retVal))
                {
                    graphics.Clear(Color.White);
                    graphics.DrawImage(drawn, new Rectangle(0, 0, width, height));
                }

                retVal.SetResolution(dpi, dpi);
            }

            return retVal;
        }

        public void Dispose()
        {
            lock (PdfiumLock)
                pointsReader.Dispose();
        }
    }
}
