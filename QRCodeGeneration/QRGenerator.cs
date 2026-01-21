using Azure.Storage.Blobs.Specialized;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using QRCoder;
using System.Net;
using IronBarCode;

namespace QRCodeGeneration
{
    public class QRGenerator
    {
        private readonly ILogger<QRGenerator> _logger;

        public QRGenerator(ILogger<QRGenerator> logger)
        {
            _logger = logger;
        }

        [Function("GenerateIronQR")]
        public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequestData req,
        [FromQuery] string text,
        [BlobInput("qr-codes/{text}.png")] BlockBlobClient inputQRCode,
        [BlobInput("qr-codes/{text}.png")] BlockBlobClient outputQRCode
            )
        {
            _logger.LogInformation("Starting GenerateQR function.");

            // If the text was not provided, return 400 response with a descriptive message
            if (string.IsNullOrWhiteSpace(text))
            {
                HttpResponseData? badRequestResponse = req.CreateResponse(HttpStatusCode.BadRequest);

                await badRequestResponse.WriteStringAsync("You should provide a request body to generate a QR code, example: {\"text\": \"https://www.bing.com\"}.");

                return badRequestResponse;
            }

            byte[]? qrCodeImage = null;
            var qrImageResponse = req.CreateResponse(HttpStatusCode.OK);
            qrImageResponse.Headers.Add("Content-Type", "image/png");
            
            // Check if the blob exists in the storage and store the content in a byte array
            if (await inputQRCode.ExistsAsync())
            {
                using (var ms = new MemoryStream())
                {
                    inputQRCode.DownloadTo(ms);
                    qrCodeImage = ms.ToArray();
                }
            }
            else
            {
                // If the file was not found in blob storage, generate a new on using QRCoder and save to to Azure Storage
                
                // Uncomment this code and comment the IronBarcode code below to use QRCoder
                //using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
                //using (QRCodeData qrCodeData = qrGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q))
                //using (PngByteQRCode qrCode = new PngByteQRCode(qrCodeData))
                //{
                //    qrCodeImage = qrCode.GetGraphic(20);

                //    using (var ms = new MemoryStream(qrCodeImage, false))
                //    {
                //        await outputQRCode.UploadAsync(ms);
                //    }
                //}
                
                // Using IronBarcode library to generate QR code
                var qrCode = BarcodeWriter.CreateBarcode(text, BarcodeEncoding.QRCode);
                qrCode.SetMargins(10);
                qrCodeImage = qrCode.ToPngBinaryData();
                using (var ms = new MemoryStream(qrCodeImage, false))
                {
                    await outputQRCode.UploadAsync(ms);
                }
            }

            await qrImageResponse.Body.WriteAsync(qrCodeImage!, 0, qrCodeImage!.Length);

            _logger.LogInformation($"Generate QR function generated a QR code for text {text}.");

            return qrImageResponse;
        }
    }
}
