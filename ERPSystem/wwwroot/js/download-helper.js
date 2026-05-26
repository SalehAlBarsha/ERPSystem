window.downloadFileFromByteArray = (fileName, bytes) => {
    var blob = new Blob([bytes], { type: "application/octet-stream" });
    var link = document.createElement('a');
    link.href = window.URL.createObjectURL(blob);
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
};
