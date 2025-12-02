using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace Structor.UI.Components
{
    /// <summary>
    /// Handles image attachment operations
    /// </summary>
    public class ImageHandler
    {
        /// <summary>
        /// Currently attached image
        /// </summary>
        public BitmapSource AttachedImage { get; private set; }

        /// <summary>
        /// Base64 encoded version of attached image
        /// </summary>
        public string AttachedImageBase64 { get; private set; }

        /// <summary>
        /// Event raised when image attachment changes
        /// </summary>
        public event EventHandler<ImageAttachmentEventArgs> ImageAttachmentChanged;

        /// <summary>
        /// Sets the attached image
        /// </summary>
        public void SetAttachedImage(BitmapSource image)
        {
            AttachedImage = image;
            AttachedImageBase64 = ConvertImageToBase64(image);

            ImageAttachmentChanged?.Invoke(this, new ImageAttachmentEventArgs
            {
                Image = image,
                ImageBase64 = AttachedImageBase64,
                HasImage = true
            });
        }

        /// <summary>
        /// Clears the attached image
        /// </summary>
        public void ClearAttachedImage()
        {
            AttachedImage = null;
            AttachedImageBase64 = null;

            ImageAttachmentChanged?.Invoke(this, new ImageAttachmentEventArgs
            {
                Image = null,
                ImageBase64 = null,
                HasImage = false
            });
        }

        /// <summary>
        /// Checks if there's an attached image
        /// </summary>
        public bool HasAttachedImage => !string.IsNullOrEmpty(AttachedImageBase64);

        /// <summary>
        /// Converts a BitmapSource to base64 string
        /// </summary>
        public static string ConvertImageToBase64(BitmapSource image)
        {
            if (image == null) return null;

            using (MemoryStream ms = new MemoryStream())
            {
                // Use PNG encoder for best quality
                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                encoder.Save(ms);

                byte[] imageBytes = ms.ToArray();
                return Convert.ToBase64String(imageBytes);
            }
        }

        /// <summary>
        /// Loads an image from a file path
        /// </summary>
        public BitmapImage LoadImageFromFile(string filePath)
        {
            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(filePath);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }

    /// <summary>
    /// Event args for image attachment changes
    /// </summary>
    public class ImageAttachmentEventArgs : EventArgs
    {
        public BitmapSource Image { get; set; }
        public string ImageBase64 { get; set; }
        public bool HasImage { get; set; }
    }
}
